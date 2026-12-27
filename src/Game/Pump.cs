using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMod
{
    /// <summary>The mod's frame. HideAndDontSave keeps it through scene changes, and it is checked again at each one.</summary>
    [DefaultExecutionOrder(10000)]
    internal sealed class Pump : MonoBehaviour
    {
        private static Pump _current;

        /// <summary>Extra work for the start of each frame. The dev bridge uses it.</summary>
        public static event Action EachFrame;

        public static void Start()
        {
            Ensure();
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                Plugin.Log.LogInfo("[scene] " + scene.name + " (" + mode + ")");
                Ensure();
            };
        }

        private static void Ensure()
        {
            if (_current != null) return;
            var holder = new GameObject(ModInfo.Name) { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(holder);
            _current = holder.AddComponent<Pump>();
            Plugin.Log.LogInfo("[startup] frame object made");
        }

        public static void Run(IEnumerator routine) => _current.StartCoroutine(routine);

        private bool _ran;

        private void Update()
        {
            if (!_ran)
            {
                _ran = true;
                Plugin.Log.LogInfo("[startup] first frame, keyboard " + (UnityEngine.InputSystem.Keyboard.current == null ? "MISSING" : "present")
                    + ", window " + (Application.isFocused ? "in front" : "not in front"));
            }
            Work.Restart();
            Guard("frame", () => EachFrame?.Invoke());
            Guard("commands", Commands.Read);
            Work.Stop();
        }

        /// <summary>Focus and speech go out at the end of the frame, after the game has finished setting its text. With no signal and no key there
        /// is nothing to do. It is the frame that runs, as Unity's objects may only be read from it.</summary>
        private void LateUpdate()
        {
            Work.Start();
            Guard("screen", Host.Tick);
            Guard("speech", Speech.Send);
            Work.Stop();
            Pace();
        }

        private static readonly System.Diagnostics.Stopwatch Work = new System.Diagnostics.Stopwatch();
        private static float _paceSince;
        private static int _frames;
        private static double _spent, _most;

        /// <summary>Now and then the log gets how fast the game runs and how much of each frame is ours, to tell the two apart.</summary>
        private static void Pace()
        {
            double took = Work.Elapsed.TotalMilliseconds;
            _spent += took;
            _most = Math.Max(_most, took);
            _frames++;
            float passed = Time.unscaledTime - _paceSince;
            if (passed < 30f) return;
            Plugin.Log.LogInfo(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[pace] {0:0} frames a second, ours {1:0.0} ms of each, {2:0} at most, on {3}; looks asked for by: {4}", _frames / passed, _spent / _frames, _most, Host.Screen?.Name ?? "nothing", Signals.TakeCounts()));
            _paceSince = Time.unscaledTime;
            _frames = 0;
            _spent = _most = 0;
        }

        private static string _lastError;
        private static int _repeats;

        /// <summary>An error that comes back every frame is written once, then only counted.</summary>
        private static void Guard(string what, Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                var text = "[" + what + "] " + e;
                if (text == _lastError)
                {
                    if (++_repeats % 1000 == 0) Plugin.Log.LogError("[" + what + "] the same error, " + _repeats + " times more");
                    return;
                }
                _lastError = text;
                _repeats = 0;
                Plugin.Log.LogError(text);
            }
        }
    }
}
