using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WallDance.Editor
{
    [InitializeOnLoad]
    public static class PrototypeValidation
    {
        private const string PendingKey = "WallDance.Validation.Pending";
        private const string ResultKey = "WallDance.Validation.ExitCode";
        private static readonly List<string> checks = new List<string>();
        private static readonly List<string> errors = new List<string>();
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
        private static RibbonPrototype livePrototype;
        private static double liveStart;

        [Serializable]
        private sealed class Report
        {
            public string unityVersion;
            public bool passed;
            public string[] checks;
            public string[] errors;
        }

        static PrototypeValidation()
        {
            if (SessionState.GetBool(PendingKey, false)) Attach();
        }

        [MenuItem("Wall Dance/Validate Prototype")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before validating.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetBool(PendingKey, true);
            SessionState.SetInt(ResultKey, 1);
            Attach();
            EditorSceneManager.OpenScene("Assets/Scenes/Prototype.unity");
            // Let the editor finish its first startup callbacks before entering Play Mode.
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        private static void Attach()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                errors.Add(message);
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.delayCall += CheckRuntime;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(PendingKey, false);
                EditorApplication.playModeStateChanged -= OnPlayMode;
                Application.logMessageReceived -= OnLog;
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(ResultKey, 1));
            }
        }

        private static T Field<T>(RibbonPrototype prototype, string name)
        {
            var field = typeof(RibbonPrototype).GetField(name, PrivateInstance);
            if (field == null) throw new MissingFieldException(name);
            return (T)field.GetValue(prototype);
        }

        private static void SetField(RibbonPrototype prototype, string name, object value)
        {
            var field = typeof(RibbonPrototype).GetField(name, PrivateInstance);
            if (field == null) throw new MissingFieldException(name);
            field.SetValue(prototype, value);
        }

        private static void Call(RibbonPrototype prototype, string name, params object[] arguments)
        {
            var method = typeof(RibbonPrototype).GetMethod(name, PrivateInstance);
            if (method == null) throw new MissingMethodException(name);
            method.Invoke(prototype, arguments);
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException(name);
            checks.Add(name);
        }

        private static void Near(double actual, double expected, string name, double tolerance = 0.01)
        {
            Require(!double.IsNaN(actual) && Math.Abs(actual - expected) <= tolerance,
                name + $" (actual {actual:0.####}, expected {expected:0.####})");
        }

        private static void CheckRuntime()
        {
            RibbonPrototype prototype = null;
            try
            {
                var prototypes = UnityEngine.Object.FindObjectsByType<RibbonPrototype>(FindObjectsSortMode.None);
                Require(prototypes.Length == 1, "Scene instantiates one prototype");
                prototype = prototypes[0];
                var view = Field<Camera>(prototype, "view");
                Require(view != null && view.orthographic, "Runtime orthographic camera exists");
                Near(view.orthographicSize, 5.4, "Camera height is 1080 design pixels");
                var material = Field<Material>(prototype, "lineMaterial");
                Require(material != null && material.shader.isSupported, "Packaged ribbon shader is supported on GPU");
                Require(Field<Transform>(prototype, "head").GetComponent<SpriteRenderer>().sprite != null,
                    "Ribbon head sprite exists");
                var font = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
                Require(font != null, "Chinese UI font is bundled with the project");
                bool hasCharacters = true;
                foreach (char character in "壁上乐舞箜篌莲池竹笛云海琵琶天宫碰撞次数接触边界通道内开始操作暂停继续0123456789px/s")
                    hasCharacters &= font.HasCharacter(character);
                Require(hasCharacters, "Bundled font contains Chinese UI and numeric glyphs");
                var background = Field<Texture2D>(prototype, "backgroundTexture");
                Require(background != null && background.width == 12693 && background.height == 1080,
                    "Supplied panorama retains original texture resolution");
                Require(background.name == "dunhuang-four-scene-panorama", "Clean panorama is used without baked-in annotation");
                var route = Field<RouteProfile>(prototype, "route");
                Require(route.Count == 645 && route.X[route.Count - 1] == 15456,
                    "Corridor uses geometry traced from the black-line annotation");
                bool correctWidth = true;
                for (int i = 0; i < route.Count; i++)
                    correctWidth &= Math.Abs(route.Upper[i] - route.Lower[i] - 180) < 0.001;
                Require(correctWidth, "Black centreline has 90 design pixels of space above and below");
                var boundary = prototype.transform.Find("Upper corridor boundary").GetComponent<LineRenderer>();
                Require(boundary.positionCount == route.Count, "Visible boundary uses the collision geometry");

                Call(prototype, "StartRun", false);
                var music = Field<AudioSource>(prototype, "music");
                Require(music.clip != null && music.clip.name == "Silk Road Solemnity",
                    "Supplied music is assigned to the runtime audio source");
                Require(music.loop && music.spatialBlend == 0 && music.isPlaying,
                    "Starting a run plays looping non-spatial background music");
                Require(view.GetComponent<AudioListener>() != null, "Camera has an audio listener");
                double initialY = Field<PrototypeRun>(prototype, "run").Motion.Y;
                SetField(prototype, "held", true);
                Call(prototype, "AdvanceSimulationTo", 1.0);
                var manual = Field<PrototypeRun>(prototype, "run");
                double heldY = manual.Motion.Y;
                Require(heldY > initialY, "Manual hold raises ribbon");
                Near(manual.Motion.X, 336, "Manual input preserves 240 px/s horizontal speed");
                SetField(prototype, "held", false);
                Call(prototype, "AdvanceSimulationTo", 4.0);
                Require(manual.Motion.Y < heldY, "Manual release lowers ribbon");
                Near(manual.Motion.X, 1056, "Released input preserves 240 px/s horizontal speed");

                Call(prototype, "StartRun", false);
                Call(prototype, "AdvanceSimulationTo", 10.0);
                var colliding = Field<PrototypeRun>(prototype, "run");
                Require(colliding.Collisions.Count > 0, "Leaving the corridor records a collision");
                int collisions = colliding.Collisions.Count;
                Call(prototype, "AdvanceSimulationTo", 20.0);
                Require(colliding.Collisions.Count == collisions, "Continuous outside contact is not counted every frame");
                Call(prototype, "AdvanceSimulationTo", 60.0);
                Near(colliding.Motion.X, 14496, "Collision does not stop or reset progress");

                Call(prototype, "StartRun", false);
                var clock = Field<PrototypeSession>(prototype, "session");
                double now = Time.unscaledTimeAsDouble;
                clock.Start(now - 10);
                Call(prototype, "TogglePause");
                double pausedTime = clock.Time;
                double pausedX = Field<PrototypeRun>(prototype, "run").Motion.X;
                Require(!clock.Running, "Runtime pause stops clock");
                Require(!music.isPlaying, "Gameplay pause pauses background music");
                clock.Tick(now + 100);
                Near(clock.Time, pausedTime, "Paused wall time does not enter simulation");
                Near(Field<PrototypeRun>(prototype, "run").Motion.X, pausedX, "Pause preserves ribbon position");
                Call(prototype, "TogglePause");
                Require(clock.Running, "Runtime resume continues clock");
                Require(music.isPlaying, "Gameplay resume resumes background music");
                clock.Tick(Time.unscaledTimeAsDouble + 100);
                Call(prototype, "UpdateMusic");
                Require(!music.isPlaying, "Run completion stops background music");

                Call(prototype, "StartRun", true);
                Require(music.isPlaying && music.time < 0.1f, "Restart plays music from the beginning");
                var demo = Field<PrototypeRun>(prototype, "run");
                var ribbon = Field<ProceduralRibbon>(prototype, "ribbon");
                for (int frame = 1; frame <= 1200; frame++)
                {
                    Call(prototype, "AdvanceSimulationTo", frame / 60.0);
                    Call(prototype, "UpdateVisuals");
                }
                Require(ribbon.Model.ActiveCount < 140, "Only dynamic and transition samples are simulated");
                CheckLiveSeam(ribbon);
                float textureLength = ribbon.Settings.textureLength;
                float staticOpacity = ribbon.Settings.staticOpacity;
                ribbon.Settings.textureLength *= 0.5f;
                ribbon.Settings.staticOpacity = 0.6f;
                ribbon.UpdateRibbon(20, false);
                CheckLiveSeam(ribbon);
                var ribbonMaterial = ribbon.WorldRoot.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial;
                Near(ribbonMaterial.GetFloat("_StaticOpacity"), 0.6, "Inspector static opacity updates the material");
                ribbon.Settings.textureLength = textureLength;
                ribbon.Settings.staticOpacity = staticOpacity;
                ribbon.UpdateRibbon(20, false);
                CheckRibbonPixels(view, ribbon);
                int firstChunkUploads = ribbon.StaticUploadsAt(0);
                Vector3 frozenVertex = ribbon.StaticMeshAt(0).vertices[0];
                for (int frame = 1201; frame <= 3600; frame++)
                    Call(prototype, "AdvanceSimulationTo", frame / 60.0);
                Call(prototype, "UpdateVisuals");
                Near(demo.Motion.Time, 60, "Runtime demo reaches 60 seconds");
                Near(demo.Motion.X, 14496, "Runtime demo reaches correct end coordinate");
                Require(demo.Collisions.Count == 0, "Runtime demo follows the supplied corridor without collisions");
                var head = Field<Transform>(prototype, "head");
                Near(head.position.x, 144.96, "Renderer follows simulated head");
                Near(view.WorldToViewportPoint(head.position).x, 0.5, "End head is horizontally centred", 0.001);
                Near(view.transform.position.y, 5.4, "Camera never follows ribbon vertically");
                Require(ribbon.Texture != null && ribbon.Texture.isReadable, "Custom ribbon PNG is assigned and readable");
                Require(ribbon.Model.Count > 3000 && ribbon.StaticChunkCount > 1, "Procedural ribbon preserves world-space history in chunks");
                Near(ribbon.Model.Head.X, head.position.x, "Ribbon mesh head follows true player position");
                Require(ribbon.WorldRoot.parent == null && ribbon.WorldRoot.position == Vector3.zero,
                    "Ribbon history is independent of player and camera transforms");
                Require(ribbon.Model.FullyFrozen, "Completed ribbon settles completely onto the true trajectory");
                Require(ribbon.StaticUploadsAt(0) == firstChunkUploads && ribbon.StaticMeshAt(0).vertices[0] == frozenVertex,
                    "Advancing the head never uploads or moves an already completed chunk");
                CheckFrozenMeshes(ribbon);
                var guide = Field<LineRenderer>(prototype, "guide");
                Require(guide.positionCount == 1, "Future guide ends at the end of the timeline");

                Call(prototype, "StartRun", false);
                Require(Field<PrototypeRun>(prototype, "run").Collisions.Count == 0 && ribbon.StaticChunkCount == 0 && ribbon.Model.Count == 1,
                    "Restart clears collision count and ribbon meshes");
                Call(prototype, "SetViewport");
                Near(view.pixelRect.width / view.pixelRect.height, 16.0 / 9.0, "Game viewport retains 16:9", 0.005);
                Call(prototype, "UpdateVisuals");
                CheckPixels(view, Field<Transform>(prototype, "head").position);
                Require(errors.Count == 0, "No runtime errors or exceptions");
                SessionState.SetInt(ResultKey, 0);
            }
            catch (Exception exception)
            {
                errors.Add(exception.ToString());
                SessionState.SetInt(ResultKey, 1);
            }
            finally
            {
                if (prototype != null && SessionState.GetInt(ResultKey, 1) == 0)
                {
                    livePrototype = prototype;
                    Call(prototype, "StartRun", true);
                    liveStart = EditorApplication.timeSinceStartup;
                    EditorApplication.update += WatchRealtimeDemo;
                    Debug.Log("WallDance validation: starting 60-second real-time demo");
                }
                else Finish();
            }
        }

        private static void WatchRealtimeDemo()
        {
            try
            {
                var run = Field<PrototypeRun>(livePrototype, "run");
                if (run.Motion.Time < 60)
                {
                    if (EditorApplication.timeSinceStartup - liveStart > 75)
                        throw new TimeoutException("Real-time demo did not finish within 75 seconds.");
                    return;
                }
                var clock = Field<PrototypeSession>(livePrototype, "session");
                var ribbon = Field<ProceduralRibbon>(livePrototype, "ribbon");
                if (!ribbon.Model.FullyFrozen)
                {
                    if (EditorApplication.timeSinceStartup - liveStart > 75)
                        throw new TimeoutException("Ribbon tail did not finish solidifying.");
                    return;
                }
                Require(!clock.Running && clock.Time == 60, "Real-time demo stops clock at 60 seconds");
                Near(run.Motion.X, 14496, "Real-time Update reaches final coordinate");
                Require(run.Collisions.Count == 0, "Real-time Update follows the supplied corridor without collisions");
                var view = Field<Camera>(livePrototype, "view");
                var head = Field<Transform>(livePrototype, "head");
                Near(view.WorldToViewportPoint(head.position).x, 0.5, "Real-time demo ends horizontally centred", 0.001);
                Require(errors.Count == 0, "Real-time demo has no runtime errors");
                Require(ribbon.StaticChunkCount > 1 && ribbon.Model.ActiveCount == 0,
                    "Real-time final ribbon is cached and no longer simulated");
                CheckFrozenMeshes(ribbon);
            }
            catch (Exception exception)
            {
                errors.Add(exception.ToString());
                SessionState.SetInt(ResultKey, 1);
            }
            EditorApplication.update -= WatchRealtimeDemo;
            Finish();
        }

        private static void Finish()
        {
            var report = new Report
            {
                unityVersion = Application.unityVersion,
                passed = SessionState.GetInt(ResultKey, 1) == 0,
                checks = checks.ToArray(),
                errors = errors.ToArray()
            };
            Directory.CreateDirectory(".agent");
            File.WriteAllText(".agent/unity-validation-2026-11-28.json", JsonUtility.ToJson(report, true));
            Debug.Log($"WallDance validation: {(report.passed ? "PASS" : "FAIL")}, {checks.Count} checks, {errors.Count} errors");
            EditorApplication.ExitPlaymode();
        }

        private static void CheckFrozenMeshes(ProceduralRibbon ribbon)
        {
            Vector3[] first = ribbon.StaticMeshAt(0).vertices;
            int uploads = ribbon.StaticUploadsAt(0);
            ribbon.UpdateRibbon(60, true);
            Vector3[] unchanged = ribbon.StaticMeshAt(0).vertices;
            bool same = first.Length == unchanged.Length;
            for (int i = 0; i < first.Length && same; i++) same &= first[i] == unchanged[i];
            Require(same && ribbon.StaticUploadsAt(0) == uploads, "Frozen chunk vertices are never rewritten after caching");
            bool seamless = true;
            bool uvSeamless = true;
            for (int i = 1; i < ribbon.StaticChunkCount; i++)
            {
                Mesh previous = ribbon.StaticMeshAt(i - 1);
                Vector3[] a = previous.vertices;
                Vector3[] b = ribbon.StaticMeshAt(i).vertices;
                int rows = (int)previous.GetIndexCount(0) / 6 + 1;
                seamless &= a[(rows - 1) * 2] == b[0] && a[(rows - 1) * 2 + 1] == b[1];
                Vector2[] auv = previous.uv;
                Vector2[] buv = ribbon.StaticMeshAt(i).uv;
                uvSeamless &= auv[(rows - 1) * 2] == buv[0] && auv[(rows - 1) * 2 + 1] == buv[1];
            }
            Require(seamless, "Frozen mesh chunks share identical seam vertices");
            Require(uvSeamless, "Frozen mesh chunks share continuous texture coordinates");
        }

        private static void CheckLiveSeam(ProceduralRibbon ribbon)
        {
            Mesh last = ribbon.StaticMeshAt(ribbon.StaticChunkCount - 1);
            int rows = (int)last.GetIndexCount(0) / 6 + 1;
            Vector3[] frozen = last.vertices;
            Vector3[] active = ribbon.ActiveMesh.vertices;
            Require(frozen[(rows - 1) * 2] == active[0] && frozen[(rows - 1) * 2 + 1] == active[1],
                "Static and moving meshes share the same boundary edge");
            Vector2[] frozenUV = last.uv;
            Vector2[] activeUV = ribbon.ActiveMesh.uv;
            Require(frozenUV[(rows - 1) * 2] == activeUV[0] && frozenUV[(rows - 1) * 2 + 1] == activeUV[1],
                "Static and moving meshes share the same texture edge");
        }

        private static void CheckRibbonPixels(Camera view, ProceduralRibbon ribbon)
        {
            var target = new RenderTexture(1280, 720, 24);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture oldActive = RenderTexture.active;
            RenderTexture oldTarget = view.targetTexture;
            Rect oldRect = view.rect;
            try
            {
                view.rect = new Rect(0, 0, 1, 1);
                view.targetTexture = target;
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false);
                Color32[] shown = image.GetPixels32();
                ribbon.WorldRoot.gameObject.SetActive(false);
                view.Render();
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false);
                Color32[] hidden = image.GetPixels32();
                int changed = 0;
                for (int i = 0; i < shown.Length; i++)
                    if (Math.Abs(shown[i].r - hidden[i].r) + Math.Abs(shown[i].g - hidden[i].g) + Math.Abs(shown[i].b - hidden[i].b) > 12)
                        changed++;
                Require(changed > 200, "GPU draws the PNG ribbon mesh over the mural");
            }
            finally
            {
                ribbon.WorldRoot.gameObject.SetActive(true);
                view.targetTexture = oldTarget;
                view.rect = oldRect;
                RenderTexture.active = oldActive;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static void CheckPixels(Camera view, Vector3 head)
        {
            var target = new RenderTexture(1280, 720, 24);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture oldActive = RenderTexture.active;
            RenderTexture oldTarget = view.targetTexture;
            Rect oldRect = view.rect;
            try
            {
                view.rect = new Rect(0, 0, 1, 1);
                view.targetTexture = target;
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false);
                image.Apply();
                Vector3 position = view.WorldToViewportPoint(head);
                Color pixel = image.GetPixel((int)(position.x * 1280), (int)(position.y * 720));
                Require(pixel.r > 0.8f && pixel.g > 0.7f && pixel.b < 0.75f,
                    $"GPU renders the gold ribbon head ({pixel})");
                var colours = new HashSet<Color32>();
                for (int y = 100; y < 650; y += 25)
                    for (int x = 100; x < 1200; x += 25)
                        colours.Add(image.GetPixel(x, y));
                Require(colours.Count > 100, "GPU renders the supplied detailed panorama instead of a flat canvas");
            }
            finally
            {
                view.targetTexture = oldTarget;
                view.rect = oldRect;
                RenderTexture.active = oldActive;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
