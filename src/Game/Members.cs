using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace AccessMod
{
    /// <summary>A private field of the game's. When an update renames it, the failure is logged once and every read gives the default,
    /// so only the line that needed it is poorer. dev/HookCheck resolves all of them against the game without running it.</summary>
    internal sealed class Member<TOwner, TValue>
    {
        private readonly FieldInfo _field;

        public Member(string name)
        {
            _field = typeof(TOwner).GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Members.Report(typeof(TOwner).Name + "." + name, _field != null && typeof(TValue).IsAssignableFrom(_field.FieldType));
            if (_field != null && !typeof(TValue).IsAssignableFrom(_field.FieldType)) _field = null;
        }

        public TValue Of(TOwner owner) => _field == null || owner == null ? default : (TValue)_field.GetValue(owner);
    }

    internal static class Members
    {
        public static int Found { get; private set; }
        public static readonly List<string> Missing = new List<string>();

        public static void Report(string name, bool found)
        {
            if (found) { Found++; return; }
            Missing.Add(name);
            Plugin.Log?.LogError("[members] the game has no usable " + name + " any more");
        }

        /// <summary>Resolves them all now, so what is missing is known at startup and not in the middle of a fight.</summary>
        public static void TouchAll()
        {
            foreach (var type in typeof(Members).Assembly.GetTypes())
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(Member<,>))
                    {
                        RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                        break;
                    }
        }
    }
}
