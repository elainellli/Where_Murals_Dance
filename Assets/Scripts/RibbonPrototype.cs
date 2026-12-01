using System;
using UnityEngine;

namespace WallDance
{
    public sealed class RibbonPrototype : MonoBehaviour
    {
        [SerializeField] private PrototypeSettings settings = new PrototypeSettings();
        [SerializeField] private Texture2D backgroundTexture;
        [SerializeField] private AudioClip backgroundMusic;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.7f;
        private AudioSource music;
        private bool musicPaused;
        private readonly PrototypeSession session = new PrototypeSession();
        private readonly Color ink = new Color(1f, 0.9f, 0.55f);
        private readonly Color guideColor = new Color(1f, 0.97f, 0.85f, 0.8f);
        private readonly string[] sectionNames = { "01  山川 · 入画", "02  箜篌 · 莲池", "03  竹笛 · 云海", "04  琵琶 · 天宫" };
        private PrototypeRun run;
        private RouteProfile route;
        private RibbonMotion motion => run.Motion;
        private Camera view;
        private Transform head;
        private ProceduralRibbon ribbon;
        private LineRenderer guide;
        private Material lineMaterial;
        private Texture2D circleTexture;
        private Sprite circleSprite;
        private Sprite backgroundSprite;
        private Vector3[] reference;
        private GUIStyle labelStyle;
        private GUIStyle titleStyle;
        private GUIStyle buttonStyle;
        private Font uiFont;
        private int activeTouchId = -1;
        private bool demo;
        private bool held;
        private bool pointerCaptured;
        private bool focusPaused;
        private const int SamplesPerSecond = PrototypeRun.SampleRate;
        private const float UiHeight = 110;

        // ADD: exposed read-only timeline position for optional camera transition component
        public double TimeSeconds => motion == null ? 0d : motion.Time;

        private void Awake()
        {
            settings.Validate();
            Application.targetFrameRate = 60;
            Input.simulateMouseWithTouches = false;
            var cameraObject = new GameObject("Horizontal camera");
            cameraObject.transform.SetParent(transform, false);
            view = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            if (backgroundMusic == null) throw new InvalidOperationException("Background music is not assigned.");
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.clip = backgroundMusic;
            music.loop = true;
            music.spatialBlend = 0;
            music.volume = musicVolume;
            view.orthographic = true;
            view.orthographicSize = 5.4f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.975f, 0.973f, 0.955f);
            view.nearClipPlane = 0.1f;
            view.farClipPlane = 30;
            view.transform.position = new Vector3(9.6f, 5.4f, -10);

            Shader shader = Resources.Load<Shader>("Ribbon");
            if (shader == null) throw new InvalidOperationException("Resources/Ribbon.shader is missing.");
            lineMaterial = new Material(shader);
            TextAsset routeAsset = Resources.Load<TextAsset>("Route/corridor");
            if (routeAsset == null) throw new InvalidOperationException("Route/corridor.csv is missing.");
            route = RouteProfile.Parse(routeAsset.text);
            run = new PrototypeRun(settings, route, false);
            CreateCircleSprite();
            BuildMap();
            BuildReference();
            ribbon = GetComponent<ProceduralRibbon>();
            if (ribbon == null) throw new InvalidOperationException("ProceduralRibbon component is missing.");
            guide = MakeLine("Next 2.4 seconds", 0.025f, guideColor, 1);
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(guideColor, 0), new GradientColorKey(guideColor, 1) },
                new[] { new GradientAlphaKey(0.65f, 0), new GradientAlphaKey(0.65f, 0.5f), new GradientAlphaKey(0, 1) });
            guide.colorGradient = gradient;
            head = MakeCircle("Ribbon head", Vector3.zero, 0.20f, ink, 7).transform;
            var halo = MakeCircle("Ribbon head outline", Vector3.zero, 0.28f, new Color(0.12f, 0.22f, 0.2f), 6);
            halo.transform.SetParent(head, true);
            ResetRibbon();
        }

        private Vector3 World(double x, double y) => new Vector3((float)(x / PrototypeSettings.PixelsPerUnit),
            (float)(y / PrototypeSettings.PixelsPerUnit), 0);

        private LineRenderer MakeLine(string name, float width, Color color, int order)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = color;
            line.numCapVertices = 6;
            line.numCornerVertices = 4;
            line.sortingOrder = order;
            line.positionCount = 0;
            return line;
        }

        private void CreateCircleSprite()
        {
            const int size = 64;
            circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32));
                    pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(31.5f - distance));
                }
            circleTexture.SetPixels(pixels);
            circleTexture.Apply();
            circleSprite = Sprite.Create(circleTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }

        private GameObject MakeCircle(string name, Vector3 position, float diameter, Color color, int order)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            obj.transform.localScale = Vector3.one * diameter;
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = circleSprite;
            renderer.sharedMaterial = lineMaterial;
            renderer.color = color;
            renderer.sortingOrder = order;
            return obj;
        }

        private void BuildMap()
        {
            if (backgroundTexture == null) throw new InvalidOperationException("The panorama texture is not assigned.");
            backgroundSprite = Sprite.Create(backgroundTexture,
                new Rect(0, 0, backgroundTexture.width, backgroundTexture.height), Vector2.one * 0.5f,
                100, 0, SpriteMeshType.FullRect);
            var background = new GameObject("Four-scene panorama");
            background.transform.SetParent(transform, false);
            background.transform.position = World(settings.MapWidth * 0.5, PrototypeSettings.Height * 0.5);
            background.transform.localScale = new Vector3((float)(settings.MapWidth / backgroundTexture.width),
                (float)(PrototypeSettings.Height / backgroundTexture.height), 1);
            var renderer = background.AddComponent<SpriteRenderer>();
            renderer.sprite = backgroundSprite;
            renderer.sharedMaterial = lineMaterial;
            renderer.sortingOrder = -10;
            var lower = MakeLine("Lower corridor boundary", 0.032f, new Color(0.15f, 0.28f, 0.25f, 0.75f), 0);
            var upper = MakeLine("Upper corridor boundary", 0.032f, new Color(0.15f, 0.28f, 0.25f, 0.75f), 0);
            lower.positionCount = upper.positionCount = route.Count;
            for (int i = 0; i < route.Count; i++)
            {
                lower.SetPosition(i, World(route.X[i], route.Lower[i]));
                upper.SetPosition(i, World(route.X[i], route.Upper[i]));
            }
        }

        private void BuildReference()
        {
            reference = new Vector3[(int)(PrototypeSettings.Duration * SamplesPerSecond) + 1];
            for (int i = 0; i < reference.Length; i++)
            {
                double time = (double)i / SamplesPerSecond;
                reference[i] = World(PrototypeSettings.StartX + time * PrototypeSettings.HorizontalSpeed, run.ReferenceY(time));
            }
        }

        private Vector3 ReferenceAt(double time)
        {
            double index = Math.Max(0, Math.Min(reference.Length - 1, time * SamplesPerSecond));
            int a = (int)index;
            return Vector3.Lerp(reference[a], reference[Math.Min(a + 1, reference.Length - 1)], (float)(index - a));
        }

        private void ResetRibbon()
        {
            if (run != null) run.MotionSampled -= OnMotionSample;
            run = new PrototypeRun(settings, route, demo);
            ribbon.ResetTrail(World(motion.X, motion.Y));
            run.MotionSampled += OnMotionSample;
            held = pointerCaptured = false;
            activeTouchId = -1;
            UpdateVisuals();
        }

        private void StartRun(bool automatic)
        {
            demo = automatic;
            ResetRibbon();
            session.Start(Time.unscaledTimeAsDouble);
            music.Stop();
            music.Play();
            musicPaused = false;
            GUIUtility.keyboardControl = 0;
        }

        private void Update()
        {
            SetViewport();
            if (Input.GetKeyDown(KeyCode.R)) StartRun(demo);
            if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) TogglePause();
            bool inputHeld = ReadHeld();
            double now = Time.unscaledTimeAsDouble;
            session.Tick(now);
            UpdateMusic();
            if (session.Running || session.Time > motion.Time)
            {
                AdvanceSimulationTo(session.Time);
            }
            // The interval ending this frame used the previous input state.
            held = inputHeld;
            UpdateVisuals();
        }

        private void AdvanceSimulationTo(double target)
        {
            run.AdvanceTo(target, held);
        }

        private void UpdateMusic()
        {
            music.volume = musicVolume;
            if (session.Time >= PrototypeSettings.Duration)
            {
                if (music.isPlaying || musicPaused) music.Stop();
                musicPaused = false;
            }
            else if (session.Started && musicPaused == session.Running)
            {
                if (session.Running) music.UnPause();
                else music.Pause();
                musicPaused = !session.Running;
            }
        }

        private void OnMotionSample(double time, double x, double y) => ribbon.RecordPosition(time, World(x, y));

        private void SetViewport()
        {
            float windowAspect = (float)Screen.width / Math.Max(1, Screen.height);
            const float aspect = 16f / 9f;
            if (windowAspect > aspect)
            {
                float width = aspect / windowAspect;
                view.rect = new Rect((1 - width) * 0.5f, 0, width, 1);
            }
            else
            {
                float height = windowAspect / aspect;
                view.rect = new Rect(0, (1 - height) * 0.5f, 1, height);
            }
        }

        private Vector2 UiPoint(Vector2 screenPoint)
        {
            Rect rect = view.pixelRect;
            return new Vector2((screenPoint.x - rect.x) * 1920 / rect.width,
                (rect.yMax - screenPoint.y) * 1080 / rect.height);
        }

        private bool InPlayfield(Vector2 point)
        {
            Vector2 p = UiPoint(point);
            return p.x >= 0 && p.x <= 1920 && p.y >= UiHeight && p.y <= 970;
        }

        private bool ReadHeld()
        {
            if (Input.GetMouseButtonDown(0)) pointerCaptured = InPlayfield(Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) pointerCaptured = false;
            bool active = pointerCaptured && Input.GetMouseButton(0);
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began && activeTouchId < 0 && InPlayfield(touch.position))
                    activeTouchId = touch.fingerId;
                if (touch.fingerId != activeTouchId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    activeTouchId = -1;
                else active = true;
            }
            return active || Input.GetKey(KeyCode.Space);
        }

        private void TogglePause()
        {
            double now = Time.unscaledTimeAsDouble;
            // Advance to the pause timestamp before freezing, retaining the input for that interval.
            if (session.Running)
            {
                session.Tick(now);
                AdvanceSimulationTo(session.Time);
            }
            session.TogglePause(now);
            UpdateMusic();
            pointerCaptured = false;
            activeTouchId = -1;
            GUIUtility.keyboardControl = 0;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && session.Running)
            {
                TogglePause();
                focusPaused = true;
            }
            else if (focused && focusPaused)
            {
                // Require an explicit resume so a tab switch cannot cause an unintended descent.
                focusPaused = false;
                held = pointerCaptured = false;
            }
        }

        private void UpdateVisuals()
        {
            head.position = World(motion.X, motion.Y);
            ribbon.UpdateRibbon(motion.Time, motion.Time >= PrototypeSettings.Duration);
            view.transform.position = new Vector3((float)(PrototypeTimeline.CameraLeft(motion.Time, settings) / 100 + 9.6), 5.4f, -10);
            double end = Math.Min(60, motion.Time + settings.previewSeconds);
            int count = (int)Math.Ceiling((end - motion.Time) * SamplesPerSecond) + 1;
            guide.positionCount = count;
            for (int i = 0; i < count; i++)
                guide.SetPosition(i, ReferenceAt(Math.Min(end, motion.Time + (double)i / SamplesPerSecond)));
        }

        private void InitStyles()
        {
            if (labelStyle != null) return;
            uiFont = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
            if (uiFont == null) throw new InvalidOperationException("Bundled Noto Sans SC font is missing.");
            labelStyle = new GUIStyle(GUI.skin.label) { font = uiFont, fontSize = 25 };
            labelStyle.normal.textColor = new Color(0.25f, 0.3f, 0.29f);
            titleStyle = new GUIStyle(labelStyle) { fontSize = 32, fontStyle = FontStyle.Bold };
            buttonStyle = new GUIStyle(GUI.skin.button) { font = uiFont, fontSize = 24 };
        }

        private void OnGUI()
        {
            if (view == null || motion == null) return;
            InitStyles();
            Rect pixelRect = view.pixelRect;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(pixelRect.x, Screen.height - pixelRect.yMax, 0),
                Quaternion.identity, new Vector3(pixelRect.width / 1920, pixelRect.height / 1080, 1));
            Color previousColor = GUI.color;
            GUI.color = new Color(0.98f, 0.96f, 0.9f, 0.94f);
            GUI.DrawTexture(new Rect(0, 0, 1920, 120), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, 970, 1920, 110), Texture2D.whiteTexture);
            GUI.color = previousColor;
            GUI.Label(new Rect(36, 22, 600, 46), "壁上乐舞 / 操作原型", titleStyle);
            string status = !session.Started ? "准备" : session.Time >= 60 ? "完成" : session.Running ? demo ? "自动演示" : "手动操作" : "已暂停";
            GUI.Label(new Rect(36, 70, 900, 40), $"{sectionNames[PrototypeTimeline.SectionAt(motion.Time)]}    {motion.Time:00.0} / 60 s    {status}", labelStyle);
            if (GUI.Button(new Rect(1120, 26, 160, 56), session.Started ? "重新开始" : "开始操作", buttonStyle)) StartRun(false);
            if (GUI.Button(new Rect(1296, 26, 160, 56), "自动演示", buttonStyle)) StartRun(true);
            GUI.enabled = session.Started && session.Time < 60;
            if (GUI.Button(new Rect(1472, 26, 160, 56), session.Running ? "暂停 P" : "继续 P", buttonStyle)) TogglePause();
            GUI.enabled = true;
            GUI.Label(new Rect(1670, 40, 230, 46), "240 px/s", titleStyle);
            GUI.Label(new Rect(36, 985, 1700, 40), "空格 / 鼠标左键 / 触屏：按住上扬，松开下落    ·    P 暂停    ·    R 重来", labelStyle);
            GUI.Label(new Rect(36, 1028, 1850, 40), $"X {motion.X:0} px    Y {motion.Y:0} px    碰撞次数 {run.Collisions.Count}    {(run.Collisions.Touching ? "接触边界" : "通道内")}    ·    预判 {settings.previewSeconds:0.0}s", labelStyle);
            if (!session.Started || !session.Running)
            {
                string message = !session.Started ? "点击「开始操作」，试着沿灰色引导线前进" : session.Time >= 60
                    ? $"长卷完成 · 碰撞 {run.Collisions.Count} 次" : "已暂停 · 点击继续";
                GUI.color = new Color(0.98f, 0.96f, 0.9f, 0.92f);
                GUI.DrawTexture(new Rect(510, 380, 1250, 100), Texture2D.whiteTexture);
                GUI.color = previousColor;
                GUI.Label(new Rect(540, 400, 1000, 66), message, titleStyle);
            }
            GUI.matrix = previous;
        }

        private void OnDestroy()
        {
            if (lineMaterial != null) Destroy(lineMaterial);
            if (circleSprite != null) Destroy(circleSprite);
            if (backgroundSprite != null) Destroy(backgroundSprite);
            if (circleTexture != null) Destroy(circleTexture);
        }
    }
}
