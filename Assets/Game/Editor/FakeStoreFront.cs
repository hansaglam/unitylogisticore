using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using LogistiCore.Backend;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// A pretend App Store for Play in the Editor, against the local emulator only (sales plan, step 4). A purchase is
    /// written into the emulator's pretend store book by <c>backend/scripts/fake-store.mjs</c>, which refuses anything but
    /// the local emulators; the backend then checks the evidence as it will check a real one. Like a store it keeps what
    /// was paid until the game says "delivered", also from one Play to the next (while the Editor is open). The price is a
    /// word that says it is a sample. Never in a player build.
    /// </summary>
    [InitializeOnLoad]
    public sealed class FakeStoreFront : IStoreFront
    {
        public enum Next
        {
            /// <summary>The payment goes through.</summary>
            Pay = 0,

            /// <summary>The payment waits for an approval (<see cref="Approve"/>).</summary>
            Pending = 1,
            Cancel = 2,
            Fail = 3,
            NotAllowed = 4
        }

        [Serializable]
        sealed class Row
        {
            public string productId = "";
            public string store = "";
            public string transactionId = "";
            public string evidence = "";
            public bool consumable;
            public bool waiting;
            public bool finished;
        }

        [Serializable]
        sealed class Book
        {
            public List<Row> rows = new List<Row>();
        }

        const string Menu = "LogistiCore/Store/Pretend Store (local emulator)";
        const string OnKey = "LogistiCore.FakeStore.On";
        const string BookKey = "LogistiCore.FakeStore.Book";

        /// <summary>How the next pay window ends; back to <see cref="Next.Pay"/> afterwards.</summary>
        public static Next NextPurchase = Next.Pay;

        readonly Dictionary<string, bool> _products = new Dictionary<string, bool>();
        IStoreFrontListener _listener;

        static FakeStoreFront()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && On && StoreFronts.Current == null)
                    StoreFronts.Register(new FakeStoreFront());
                if (state == PlayModeStateChange.ExitingPlayMode && StoreFronts.Current is FakeStoreFront)
                    StoreFronts.Register(null);
            };
        }

        /// <summary>Used from the next Play on; off after the Editor was closed.</summary>
        public static bool On
        {
            get => SessionState.GetBool(OnKey, false);
            set => SessionState.SetBool(OnKey, value);
        }

        [MenuItem(Menu)]
        static void Toggle() => On = !On;

        [MenuItem(Menu, true)]
        static bool Tick()
        {
            UnityEditor.Menu.SetChecked(Menu, On);
            return true;
        }

        /// <summary>The bank (or the parent) approves every waiting payment; the running game hears of it at once, as from a real store.</summary>
        public static void Approve()
        {
            foreach (var row in Load().rows)
            {
                if (row.waiting)
                    Run("set " + row.store + " " + row.transactionId + " purchased", (ok, _) =>
                    {
                        if (!ok)
                            return;
                        Change(row.transactionId, r => r.waiting = false);
                        Later(() => (StoreFronts.Current as FakeStoreFront)?._listener?.Paid(Purchase(row)));
                    });
            }
        }

        public void Connect(string accountToken, StoreFrontProduct[] products, IStoreFrontListener listener)
        {
            _listener = listener;
            _products.Clear();
            foreach (var product in products)
                _products[product.ProductId] = product.Consumable;
            Later(() =>
            {
                listener.PricesChanged();
                foreach (var row in Load().rows)
                {
                    if (row.waiting)
                        listener.Pending(row.productId);
                    else if (!row.finished)
                        listener.Paid(Purchase(row));
                }
            });
        }

        public bool TryPrice(string productId, out string price)
        {
            price = _products.ContainsKey(productId) ? MapPackShopFixtures.Price() : "";
            return price.Length > 0;
        }

        public bool Buy(string productId)
        {
            if (_listener == null || !_products.TryGetValue(productId, out var consumable))
                return false;
            var listener = _listener;
            var next = NextPurchase;
            NextPurchase = Next.Pay;
            if (next == Next.Cancel || next == Next.Fail || next == Next.NotAllowed)
            {
                Later(() => listener.Stopped(productId, next == Next.Cancel ? StoreFrontStop.Cancelled : next == Next.Fail ? StoreFrontStop.Failed : StoreFrontStop.NotAllowed));
                return true;
            }

            Run("buy " + productId + " apple " + (next == Next.Pending ? "pending" : "purchased"), (ok, text) =>
            {
                var row = ok ? JsonUtility.FromJson<Row>(text) : null;
                if (row == null || string.IsNullOrEmpty(row.evidence))
                {
                    Later(() => listener.Stopped(productId, StoreFrontStop.Failed));
                    return;
                }

                row.productId = productId;
                row.consumable = consumable;
                row.waiting = next == Next.Pending;
                var book = Load();
                book.rows.Add(row);
                Save(book);
                Later(() =>
                {
                    if (row.waiting)
                        listener.Pending(productId);
                    else
                        listener.Paid(Purchase(row));
                });
            });
            return true;
        }

        public void Restore()
        {
            var listener = _listener;
            Later(() =>
            {
                foreach (var row in Load().rows)
                {
                    if (!row.consumable && !row.waiting)
                        listener.Paid(Purchase(row));
                }

                listener.RestoreEnded(true);
            });
        }

        public void Finish(StoreFrontPurchase purchase)
        {
            Change(purchase.Handle as string, row => row.finished = true);
        }

        static StoreFrontPurchase Purchase(Row row)
        {
            return new StoreFrontPurchase(row.store, row.productId, row.evidence, row.transactionId);
        }

        static Book Load()
        {
            return JsonUtility.FromJson<Book>(SessionState.GetString(BookKey, "{}")) ?? new Book();
        }

        static void Save(Book book)
        {
            SessionState.SetString(BookKey, JsonUtility.ToJson(book));
        }

        static void Change(string transactionId, Action<Row> change)
        {
            var book = Load();
            foreach (var row in book.rows)
            {
                if (row.transactionId == transactionId)
                    change(row);
            }

            Save(book);
        }

        /// <summary>As a store answers: a moment later, on the main thread, and only while the game still runs.</summary>
        static void Later(Action act)
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlaying)
                    act();
            };
        }

        /// <summary>Runs the pretend store's script away from the main thread. What it prints is never logged.</summary>
        static void Run(string arguments, Action<bool, string> done)
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "backend"));
            Task.Run(() =>
            {
                try
                {
                    var start = new ProcessStartInfo("node", "scripts/fake-store.mjs " + arguments)
                    {
                        WorkingDirectory = folder,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true
                    };
                    start.EnvironmentVariables["FIRESTORE_EMULATOR_HOST"] = "127.0.0.1:8080";
                    start.EnvironmentVariables["FIREBASE_AUTH_EMULATOR_HOST"] = "127.0.0.1:9099";
                    start.EnvironmentVariables["METADATA_SERVER_DETECTION"] = "none";
                    using (var process = Process.Start(start))
                    {
                        var text = process.StandardOutput.ReadToEnd();
                        process.WaitForExit();
                        return (process.ExitCode == 0, text);
                    }
                }
                catch (Exception)
                {
                    return (false, "");
                }
            }).ContinueWith(task => done(task.Result.Item1, task.Result.Item2), TaskScheduler.FromCurrentSynchronizationContext());
        }
    }
}
