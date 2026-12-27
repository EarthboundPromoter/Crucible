using System;
using System.IO;
using System.Linq;
using AccessMod.Core;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AccessMod
{
    /// <summary>Wires the parts together. Nothing here depends on this component staying alive.</summary>
    [BepInPlugin(Id, ModInfo.Name, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = ModInfo.Id;
        public const string Version = ModInfo.Version;

        internal static ManualLogSource Log;
        internal static Strings Strings;

        private void Awake()
        {
            Log = Logger;
            Strings = new Strings(Log.LogError);
            bool whole = true;
            void Step(string what, Action action)
            {
                try { action(); }
                catch (Exception e)
                {
                    whole = false;
                    Log.LogError("[startup] " + what + " failed: " + e);
                }
            }

            Log.LogInfo("[startup] " + ModInfo.Name + " " + Version + ", Unity " + Application.unityVersion + ", game " + Application.version);
            Step("word overrides", LoadOverrides);
            Step("settings", () => Settings.Bind(Config));
            Step("speech", () => Speech.Start(new Composer(new Markup(Words.ForIcon, Strings, Log.LogWarning), Strings)));
            Step("commands", () =>
            {
                Host.Register();
                Review.Register();
                CombatKeys.Register();
                MapScreen.Register();
                HelpScreen.Register();
                Commands.Listen();
                Signals.Start();
            });
            Step("frame", Pump.Start);
            Step("hooks", () => whole &= Patch());
            Step("private members", () =>
            {
                Members.TouchAll();
                whole &= Members.Missing.Count == 0;
                Log.LogInfo("[startup] private members read: " + Members.Found + " found, " + Members.Missing.Count + " missing");
            });
            Application.quitting += Speech.Stop;
            Log.LogInfo("[startup] speech " + (Speech.Fault == null ? "ready, through " + Prism.Speaker : "NOT ready: " + Speech.Fault));
            Speech.Raise(() => new ModNotice
            {
                Key = whole ? "mod.greeting" : "mod.greeting-broken",
                Args = new object[] { ModInfo.Name, Version },
            });
        }

        private static void LoadOverrides()
        {
            var overrides = Path.Combine(BepInEx.Paths.ConfigPath, ModInfo.Name + ".strings.txt");
            if (File.Exists(overrides)) Log.LogInfo("[strings] " + Strings.LoadOverrides(File.ReadAllLines(overrides)) + " overrides");
        }

        /// <summary>One class at a time, so a game update that breaks one hook leaves the rest working, and the
        /// player hears that something is wrong.</summary>
        private static bool Patch()
        {
            var harmony = new Harmony(Id);
            bool whole = true;
            foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
                try
                {
                    var patched = harmony.CreateClassProcessor(type).Patch();
                    if (patched == null || patched.Count == 0) throw new InvalidOperationException("nothing was patched");
                    Log.LogInfo("[hooks] ok " + type.FullName);
                }
                catch (Exception e)
                {
                    whole = false;
                    Log.LogError("[hooks] FAILED " + type.FullName + ": " + e);
                }
            }
            Log.LogInfo("[hooks] " + harmony.GetPatchedMethods().Count() + " methods");
            return whole;
        }
    }
}
