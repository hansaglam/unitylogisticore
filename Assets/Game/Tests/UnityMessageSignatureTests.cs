using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Unity calls messages (Start, Update, OnApplicationPause…) by name. A MonoBehaviour or ScriptableObject method
    /// that reuses a message name with other parameters makes Unity log "Script error (Type): Start() can not take
    /// parameters." on every reload (MapRouteLayer.Start(Slot, …) did). This test reflects over every LogistiCore
    /// assembly and fails on a message name with a signature Unity rejects. tools/check-unity-messages.py checks the
    /// same table in the sources without Unity.
    /// </summary>
    public sealed class UnityMessageSignatureTests
    {
        static readonly Type[] None = new Type[0];

        /// <summary>Message name → allowed parameter lists. Keep in step with tools/check-unity-messages.py.</summary>
        internal static readonly Dictionary<string, Type[][]> Messages = Build();

        /// <summary>Messages that must return void; the others may also be coroutines.</summary>
        internal static readonly HashSet<string> VoidOnly = new HashSet<string>
        {
            "Awake", "Update", "LateUpdate", "FixedUpdate", "OnEnable", "OnDisable", "OnDestroy", "OnValidate", "Reset",
            "OnGUI", "OnApplicationQuit", "OnDrawGizmos", "OnDrawGizmosSelected", "OnRenderImage", "OnAudioFilterRead",
            "OnAnimatorIK", "OnAnimatorMove", "OnRectTransformDimensionsChange", "OnTransformParentChanged",
            "OnTransformChildrenChanged"
        };

        static Dictionary<string, Type[][]> Build()
        {
            var messages = new Dictionary<string, Type[][]>(StringComparer.Ordinal);
            var noArgs = new[] { None };
            var plain = ("Awake Start Update LateUpdate FixedUpdate OnEnable OnDisable OnDestroy OnValidate Reset OnGUI "
                + "OnApplicationQuit OnBecameVisible OnBecameInvisible OnTransformParentChanged OnTransformChildrenChanged "
                + "OnBeforeTransformParentChanged OnRectTransformDimensionsChange OnCanvasGroupChanged OnCanvasHierarchyChanged "
                + "OnDidApplyAnimationProperties OnDrawGizmos OnDrawGizmosSelected OnPreCull OnPreRender OnPostRender "
                + "OnRenderObject OnWillRenderObject OnAnimatorMove OnMouseDown OnMouseUp OnMouseUpAsButton OnMouseEnter "
                + "OnMouseExit OnMouseOver OnMouseDrag OnParticleTrigger OnParticleSystemStopped OnParticleUpdateJobScheduled "
                + "OnServerInitialized OnConnectedToServer").Split(' ');
            foreach (var name in plain)
                messages[name] = noArgs;
            messages["OnApplicationPause"] = new[] { new[] { typeof(bool) } };
            messages["OnApplicationFocus"] = new[] { new[] { typeof(bool) } };
            messages["OnAnimatorIK"] = new[] { new[] { typeof(int) } };
            messages["OnAudioFilterRead"] = new[] { new[] { typeof(float[]), typeof(int) } };
            messages["OnRenderImage"] = new[] { new[] { typeof(RenderTexture), typeof(RenderTexture) } };
            messages["OnControllerColliderHit"] = new[] { new[] { typeof(ControllerColliderHit) } };
            messages["OnJointBreak"] = new[] { new[] { typeof(float) } };
            messages["OnJointBreak2D"] = new[] { new[] { typeof(Joint2D) } };
            messages["OnParticleCollision"] = new[] { new[] { typeof(GameObject) } };
            foreach (var phase in new[] { "Enter", "Exit", "Stay" })
            {
                messages["OnTrigger" + phase] = new[] { new[] { typeof(Collider) } };
                messages["OnTrigger" + phase + "2D"] = new[] { new[] { typeof(Collider2D) } };
                messages["OnCollision" + phase] = new[] { new[] { typeof(Collision) }, None };
                messages["OnCollision" + phase + "2D"] = new[] { new[] { typeof(Collision2D) }, None };
            }

            return messages;
        }

        /// <summary>Problems of one method that carries a message name; empty when Unity accepts it.</summary>
        internal static string Problem(MethodInfo method)
        {
            if (!Messages.TryGetValue(method.Name, out var allowed))
                return "";
            var problems = new List<string>();
            if (method.IsStatic)
                problems.Add("is static");
            var parameters = method.GetParameters();
            var matches = false;
            foreach (var signature in allowed)
            {
                if (signature.Length != parameters.Length)
                    continue;
                var same = true;
                for (var i = 0; i < signature.Length && same; i++)
                    same = parameters[i].ParameterType == signature[i];
                matches |= same;
            }

            if (!matches)
                problems.Add("takes (" + string.Join(", ", Array.ConvertAll(parameters, p => p.ParameterType.Name)) + ")");
            var returns = method.ReturnType;
            if (returns != typeof(void) && (VoidOnly.Contains(method.Name) || returns != typeof(IEnumerator)))
                problems.Add("returns " + returns.Name);
            return problems.Count == 0 ? "" : method.DeclaringType.FullName + "." + method.Name + " " + string.Join("; ", problems);
        }

        static IEnumerable<Type> UnityTypes()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var name = assembly.GetName().Name;
                if (!name.StartsWith("LogistiCore", StringComparison.Ordinal))
                    continue;
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = Array.FindAll(exception.Types, t => t != null);
                }

                foreach (var type in types)
                {
                    if (typeof(MonoBehaviour).IsAssignableFrom(type) || typeof(ScriptableObject).IsAssignableFrom(type))
                        yield return type;
                }
            }
        }

        [Test]
        public void TheRuntimeAssemblyIsScanned()
        {
            var found = false;
            foreach (var type in UnityTypes())
                found |= type == typeof(LogistiCore.Map.MapRouteLayer);
            Assert.That(found, Is.True, "the LogistiCore assemblies' MonoBehaviours are reflected over");
        }

        [Test]
        public void NoUnityMessageNameHasAWrongSignature()
        {
            const BindingFlags flags = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.Public | BindingFlags.NonPublic;
            var problems = new List<string>();
            foreach (var type in UnityTypes())
            {
                foreach (var method in type.GetMethods(flags))
                {
                    var problem = Problem(method);
                    if (problem.Length > 0)
                        problems.Add(problem);
                }
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void TheCheckFlagsAStartWithParameters()
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            Assert.That(Problem(typeof(BadStart).GetMethod("Start", flags)), Does.Contain("takes (Int32)"));
            Assert.That(Problem(typeof(BadStart).GetMethod("OnApplicationPause", flags)), Does.Contain("takes ()"));
            Assert.That(Problem(typeof(BadStart).GetMethod("Update", flags)), Does.Contain("returns IEnumerator"));
            Assert.That(Problem(typeof(GoodMessages).GetMethod("Start", flags)), Is.Empty, "Start may be a coroutine");
            Assert.That(Problem(typeof(GoodMessages).GetMethod("OnApplicationPause", flags)), Is.Empty);
        }

        // Plain classes (not MonoBehaviours): shapes for the check above, outside the assembly scan.
        internal sealed class BadStart
        {
            void Start(int slot) { }
            void OnApplicationPause() { }
            IEnumerator Update() { yield break; }
        }

        internal sealed class GoodMessages
        {
            IEnumerator Start() { yield break; }
            void OnApplicationPause(bool paused) { }
        }
    }
}
