using System;

namespace LogistiCore.Backend
{
    /// <summary>A product the store is asked about. A pack is kept (bought once, can be restored); Gold is used up and can be bought again.</summary>
    public readonly struct StoreFrontProduct
    {
        public StoreFrontProduct(string productId, bool consumable)
        {
            ProductId = productId ?? "";
            Consumable = consumable;
        }

        public string ProductId { get; }
        public bool Consumable { get; }
    }

    /// <summary>
    /// A paid purchase the store holds until it is told "delivered" (<see cref="IStoreFront.Finish"/>). The evidence goes to
    /// claimStorePurchase only; it is never shown or logged.
    /// </summary>
    public sealed class StoreFrontPurchase
    {
        public StoreFrontPurchase(string store, string productId, string evidence, object handle = null)
        {
            Store = store ?? "";
            ProductId = productId ?? "";
            Evidence = evidence ?? "";
            Handle = handle;
        }

        /// <summary><see cref="ClientStoreRequests.Apple"/> or <see cref="ClientStoreRequests.Google"/>.</summary>
        public string Store { get; }
        public string ProductId { get; }
        public string Evidence { get; }

        /// <summary>The front's own order object, for <see cref="IStoreFront.Finish"/>.</summary>
        public object Handle { get; }
    }

    /// <summary>Why a purchase ended without a payment.</summary>
    public enum StoreFrontStop
    {
        /// <summary>The player closed the store's window: nothing is said.</summary>
        Cancelled = 0,

        /// <summary>Purchases are switched off on this device or for this product.</summary>
        NotAllowed = 1,
        Failed = 2
    }

    /// <summary>What a store front reports, always on the main thread.</summary>
    public interface IStoreFrontListener
    {
        /// <summary>The store answered: prices are in (or there are none).</summary>
        void PricesChanged();

        /// <summary>
        /// Paid and not delivered yet: a purchase just made, one the store still holds from before (the game was closed, the
        /// answer was lost), or one brought back by a restore. The same purchase may be reported more than once.
        /// </summary>
        void Paid(StoreFrontPurchase purchase);

        /// <summary>The payment waits for someone's approval (a parent, a slow payment). Nothing is given yet.</summary>
        void Pending(string productId);

        void Stopped(string productId, StoreFrontStop reason);

        /// <summary>The store has reported everything it can restore (as <see cref="Paid"/>); <paramref name="ok"/> is false when it could not be asked.</summary>
        void RestoreEnded(bool ok);
    }

    /// <summary>
    /// The App Store or Google Play as the game sees it: prices, the store's own pay window, paid purchases and "delivered".
    /// Nothing here gives anything to the player; the backend does (claimStorePurchase). The real one is UnityStoreFront
    /// (phone builds, once its launch switch is on); the Editor has a pretend one for the local emulator. Without a registered front the
    /// Shop sells nothing and getMyStore is not read.
    /// </summary>
    public interface IStoreFront
    {
        /// <summary>
        /// Connects for one company: <paramref name="accountToken"/> is its pseudonym from getMyStore. The store then reports
        /// prices and every paid purchase it still holds. Called again for another company, or to ask again.
        /// </summary>
        void Connect(string accountToken, StoreFrontProduct[] products, IStoreFrontListener listener);

        /// <summary>The store's own price text, currency included; false when it gave none.</summary>
        bool TryPrice(string productId, out string price);

        /// <summary>Opens the store's pay window; false when it could not be opened.</summary>
        bool Buy(string productId);

        void Restore();

        /// <summary>Tells the store the purchase was delivered. Only after the backend said so.</summary>
        void Finish(StoreFrontPurchase purchase);
    }

    /// <summary>The one store front of this device; none until something registers it.</summary>
    public static class StoreFronts
    {
        public static IStoreFront Current { get; private set; }

        public static event Action Changed;

        public static void Register(IStoreFront front)
        {
            if (ReferenceEquals(Current, front))
                return;
            Current = front;
            Changed?.Invoke();
        }

        internal static void ResetForTests()
        {
            Current = null;
            Changed = null;
        }
    }
}
