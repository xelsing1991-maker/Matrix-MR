using UnityEngine;
using UnityEngine.Android;
using UnityEngine.Rendering;
using UnityEngine.XR;

public sealed class MatrixBootstrap : MonoBehaviour
{
    public Shader effectShader;
    public Texture2D glyphAtlas;
    private static readonly string[] Modes = { "Original", "Matrix Classic", "Neo Vision", "Wireframe", "Depth Vision", "Matrix Glitch" };
    private readonly MatrixSettings settings = new();
    private readonly FrameTiming[] timing = new FrameTiming[1];
    private CameraFeedManager feeds;
    private DepthManager depth;
    private OVRPassthroughLayer passthrough;
    private Material effect;
    private MeshRenderer overlay;
    private MatrixMenu menu;
    private AudioSource sound;
    private AudioClip tone;
    private AudioSource backdropSound;
    private AudioClip backdropClip;
    private OVRCameraRig rig;
    private Camera eyeCamera;
    private int mode, lastMode = 2, page, selected;
    private bool menuOpen, virtualRoom, tracking, rgb, depthReady, styled, introPending = true;
    private float transition, phase, quality = 1f, frameTime = 1f / 72f, nextReport;
    private float repeatAt, resetUntil, introUntil, nextMenuDraw, scanStart = -10;
    private Vector3 roomCentre, scanOrigin;
    private string lastStatus;
    private int requestedRefresh, refresh = 72;

    private void Start()
    {
        settings.Load();
        rig = FindFirstObjectByType<OVRCameraRig>();
        passthrough = rig.GetComponent<OVRPassthroughLayer>();
        var head = rig.centerEyeAnchor;
        var camera = eyeCamera = head.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        feeds = new CameraFeedManager(gameObject);
        depth = new DepthManager(gameObject);
        effect = new Material(effectShader);
        effect.SetTexture("_GlyphAtlas", glyphAtlas);
        overlay = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<MeshRenderer>();
        overlay.name = "Stereo Matrix composite";
        Destroy(overlay.GetComponent<Collider>());
        overlay.transform.SetParent(head, false);
        overlay.transform.localPosition = Vector3.forward;
        overlay.transform.localScale = Vector3.one * 3f;
        overlay.sharedMaterial = effect;
        overlay.enabled = false;
        RenderPipelineManager.beginCameraRendering += BindFrame;
        menu = new MatrixMenu(transform, camera);
        sound = gameObject.AddComponent<AudioSource>();
        var wave = new float[4608];
        for (var i = 0; i < wave.Length; i++)
        {
            var t = i / 48000f;
            wave[i] = Mathf.Sin(2f * Mathf.PI * t * (460f + 1500f * t)) *
                Mathf.Sin(Mathf.PI * i / wave.Length) * .26f;
        }
        tone = AudioClip.Create("Matrix pulse", wave.Length, 1, 48000, false);
        tone.SetData(wave, 0);
        var ambient = new float[96000];
        for (var i = 0; i < ambient.Length; i++)
        {
            var seconds = i / 48000f;
            ambient[i] = .045f * Mathf.Sin(2f * Mathf.PI * seconds * 63f) *
                (.44f + .56f * Mathf.Pow(Mathf.Sin(Mathf.PI * seconds * 2f), 2f));
        }
        backdropClip = AudioClip.Create("Matrix digital ambience", ambient.Length, 1, 48000, false);
        backdropClip.SetData(ambient, 0);
        backdropSound = gameObject.AddComponent<AudioSource>();
        backdropSound.clip = backdropClip;
        backdropSound.loop = true;
        Debug.Log("MatrixMR: запуск; исходный режим Original");
    }

    private void Update()
    {
        if (feeds == null) return;
        tracking = InputDevices.GetDeviceAtXRNode(XRNode.Head).TryGetFeatureValue(CommonUsages.isTracked, out var tracked) && tracked;
        var now = Time.unscaledTime;
        if (introPending && tracking && Application.isFocused)
        {
            introPending = false;
            introUntil = now + 6;
            menu.Show(rig.centerEyeAnchor, true);
        }
        if (introUntil > 0 && now >= introUntil) HideIntro();
        ReadInput();
        var target = settings[16] > .5f ? 90 : 72;
        if (requestedRefresh != target && OVRManager.display != null)
        {
            var available = OVRManager.display.displayFrequenciesAvailable;
            if (available != null && available.Length > 0)
            {
                requestedRefresh = target;
                refresh = System.Array.Exists(available, hz => Mathf.Abs(hz - target) < 1f) ? target : 72;
                if (System.Array.Exists(available, hz => Mathf.Abs(hz - refresh) < 1f))
                    OVRManager.display.displayFrequency = refresh;
            }
        }
        var dt = Mathf.Min(.06f, Time.unscaledDeltaTime);
        frameTime = Mathf.Lerp(frameTime, dt, .035f);
        if (menuOpen && page == MatrixMenu.Diagnostics) FrameTimingManager.CaptureFrameTimings();
        quality = Mathf.MoveTowards(quality, frameTime > 1.10f / refresh ? Mathf.Min(.45f, settings[13]) : settings[13], dt * .55f);
        var active = tracking && mode != 0 && Application.isFocused;
        var mr = active && !virtualRoom;
        passthrough.hidden = active && virtualRoom;
        backdropSound.volume = active ? settings[15] * .38f : 0f;
        if (backdropSound.volume > .001f)
        {
            if (!backdropSound.isPlaying) backdropSound.Play();
        }
        else if (backdropSound.isPlaying) backdropSound.Stop();
        feeds.SetEnabled(mr);
        rgb = mr && feeds.UpdateMaterial(effect);
        depth.SetEnabled(mr && settings[14] > .5f);
        if (!mr || settings[14] <= .5f) depthReady = false;
        var fallback = mr && !rgb;
        if (fallback != styled)
        {
            styled = fallback;
            passthrough.edgeRenderingEnabled = styled;
            passthrough.edgeColor = new Color(.1f, .5f, .23f, .45f);
            if (styled) passthrough.SetBrightnessContrastSaturation(-.15f, .13f, -.75f);
            else passthrough.DisableColorMap();
        }

        overlay.enabled = active;
        if (active)
        {
            phase += dt * settings[8] * 10f;
            effect.SetVector("_Surface", new Vector4(settings[0], settings[3], settings[4], settings[5]));
            effect.SetVector("_Rain", new Vector4(settings[1], settings[6], settings[7], settings[9]));
            effect.SetVector("_Style", new Vector4(settings[10], settings[11], settings[12], phase));
            effect.SetColor("_Tint", settings.Tint);
            effect.SetVector("_Room", new Vector4(roomCentre.x, roomCentre.y, roomCentre.z, virtualRoom ? 1 : 0));
            effect.SetVector("_Gaze", rig.centerEyeAnchor.forward);
            effect.SetVector("_ScanOrigin", scanOrigin);
            var held = !menuOpen && OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger) > .5f;
            var age = now - scanStart;
            effect.SetVector("_Pulse", new Vector4(held ? 1 : 0, Mathf.Clamp01((transition - now) / .42f),
                Mathf.Min(12, age * 5), Mathf.Clamp01(2.4f - age)));
        }

        if (menuOpen && now >= nextMenuDraw)
        {
            DrawMenu();
            nextMenuDraw = now + .15f;
        }
        if (now >= nextReport)
        {
            nextReport = now + 2;
            var status = $"mode={Modes[mode]} VR={virtualRoom} RGB={feeds.Status} depth={depthReady} tracking={tracking}";
            if (status != lastStatus) { Debug.Log("MatrixMR: " + status); lastStatus = status; }
        }
    }

    private void HideIntro()
    {
        introUntil = 0;
        introPending = false;
        if (!menuOpen) menu.Hide();
    }

    private void BindFrame(ScriptableRenderContext context, Camera camera)
    {
        if (camera != eyeCamera || !overlay.enabled) return;
        depthReady = depth.UpdateMaterial(effect);
        effect.SetVector("_Flags", new Vector4(mode, rgb ? 1 : 0, depthReady ? 1 : 0, quality));
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= BindFrame;
        if (effect) Destroy(effect);
        if (tone) Destroy(tone);
        if (backdropClip) Destroy(backdropClip);
    }

    private void ReadInput()
    {
        if (OVRInput.GetDown(OVRInput.RawButton.Y))
        {
            SetMode(0);
            SetMenu(false);
            return;
        }
        if (OVRInput.GetDown(OVRInput.RawButton.X))
        {
            if (OVRInput.Get(OVRInput.RawButton.LHandTrigger)) page = MatrixMenu.Diagnostics;
            else if (!menuOpen) page = 0;
            SetMenu(!menuOpen);
            return;
        }
        if (OVRInput.GetDown(OVRInput.RawButton.RThumbstick))
        {
            SetMode(lastMode, !virtualRoom);
            return;
        }

        var stick = OVRInput.Get(OVRInput.RawAxis2D.LThumbstick);
        bool a = OVRInput.GetDown(OVRInput.RawButton.A);
        bool b = OVRInput.GetDown(OVRInput.RawButton.B);
        if (menuOpen)
        {
            if (b)
            {
                page = (page + 1) % (MatrixMenu.Diagnostics + 1);
                selected = 0;
                resetUntil = repeatAt = nextMenuDraw = 0;
                return;
            }
            if (page == MatrixMenu.Diagnostics) return;
            var now = Time.unscaledTime;
            if (stick.magnitude < .25f) repeatAt = 0;
            if (a) ChangeRow(1, true);
            else if (stick.magnitude > .65f && now >= repeatAt)
            {
                var first = repeatAt == 0;
                repeatAt = now + (first ? .44f : .14f);
                resetUntil = nextMenuDraw = 0;
                if (Mathf.Abs(stick.y) > Mathf.Abs(stick.x))
                    selected = (selected - (int)Mathf.Sign(stick.y) + MatrixMenu.Rows) % MatrixMenu.Rows;
                else if (first || MatrixMenu.Pages[page, selected] >= 0)
                    ChangeRow((int)Mathf.Sign(stick.x), false);
            }
            return;
        }
        if (a) SetMode(mode == 0 ? lastMode : 0);
        else if (b) SetMode(virtualRoom ? 1 + mode % (Modes.Length - 1) : (mode + 1) % Modes.Length, virtualRoom);
        if (mode == 0) return;
        var intensity = OVRInput.Get(OVRInput.RawAxis2D.RThumbstick).y;
        if (Mathf.Abs(intensity) > .25f) settings.Adjust(3, intensity * Time.unscaledDeltaTime * .4f);
        if (Mathf.Abs(stick.y) > .25f) settings.Adjust(8, stick.y * Time.unscaledDeltaTime * .4f);
        if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger))
        {
            scanStart = Time.unscaledTime;
            scanOrigin = rig.centerEyeAnchor.position;
            PlayTone();
        }
    }

    private void ChangeRow(int direction, bool button)
    {
        nextMenuDraw = 0;
        var key = MatrixMenu.Pages[page, selected];
        switch (key)
        {
            case MatrixMenu.Space:
                var space = mode == 0 ? 0 : virtualRoom ? 2 : 1;
                space = (space + direction + 3) % 3;
                SetMode(space == 0 ? 0 : lastMode, space == 2);
                break;
            case MatrixMenu.View:
                var count = Modes.Length - 1;
                SetMode(mode == 0 ? lastMode : 1 + (mode - 1 + count + direction) % count, virtualRoom);
                break;
            case MatrixMenu.Look:
                var size = MatrixSettings.Profiles.Length;
                var profile = settings.Profile;
                if (profile < 0) profile = direction > 0 ? -1 : 0;
                settings.ApplyProfile((profile + direction + size) % size);
                if (mode == 0) SetMode(lastMode);
                break;
            case MatrixMenu.Reset:
                if (!button) break;
                if (resetUntil > Time.unscaledTime)
                {
                    settings.Reset();
                    resetUntil = 0;
                    if (mode != 0 && !virtualRoom) feeds.RequestAccess(true);
                }
                else resetUntil = Time.unscaledTime + 3;
                break;
            default:
                if (button && (key == 14 || key == 16)) direction = settings[key] > .5f ? -1 : 1;
                settings.Adjust(key, direction * .05f);
                if (key == 14 && !virtualRoom && mode != 0) feeds.RequestAccess(settings[14] > .5f);
                break;
        }
    }

    private void SetMode(int next, bool vr = false)
    {
        HideIntro();
        if (next != 0 && (mode == 0 || virtualRoom != vr))
        {
            var head = rig.centerEyeAnchor.position;
            var height = head.y > .55f && head.y < 2.45f ? head.y : 1.62f;
            roomCentre = head + Vector3.up * (3.2f - height);
        }
        mode = next;
        virtualRoom = next != 0 && vr;
        nextMenuDraw = resetUntil = 0;
        if (next != 0)
        {
            lastMode = next;
            if (!virtualRoom) feeds.RequestAccess(settings[14] > .5f);
            transition = Time.unscaledTime + .42f;
            PlayTone();
        }
        else PlayerPrefs.Save();
    }

    private void PlayTone()
    {
        if (settings[15] > .01f) sound.PlayOneShot(tone, settings[15]);
    }

    private void SetMenu(bool open)
    {
        HideIntro();
        menuOpen = open;
        if (!open)
        {
            menu.Hide();
            PlayerPrefs.Save();
            return;
        }
        selected = 0;
        resetUntil = nextMenuDraw = repeatAt = 0;
        menu.Show(rig.centerEyeAnchor, false);
    }

    private void DrawMenu()
    {
        var space = mode == 0 ? "Обычный вид" : virtualRoom ? "VR  /  Зал" : "MR  /  Комната";
        var title = mode == 0 ? space : space + "     " + Modes[mode];
        var help = page == MatrixMenu.Diagnostics ? "Показания в реальном времени" :
            "Левый стик   выбор и настройка        A   изменить";
        if (virtualRoom && page == 2) help = "В VR данные камер и глубины отключены";
        else if (mode != 0 && !virtualRoom && !rgb && page == 0) help = "Нет сигнала RGB   /   Показан системный Passthrough с эффектом";
        menu.Header(page, selected, title, help);
        if (page == MatrixMenu.Diagnostics)
        {
            var timed = FrameTimingManager.GetLatestTimings(1, timing) > 0;
            menu.Row(0, "Частота кадров", $"{1f / frameTime:F1} FPS");
            menu.Row(1, "CPU  /  GPU", timed ? $"{timing[0].cpuFrameTime:F1}  /  {timing[0].gpuFrameTime:F1} мс" : "Нет данных");
            menu.Row(2, "Камеры RGB", mode != 0 && !virtualRoom && !Permission.HasUserAuthorizedPermission(CameraFeedManager.PermissionName)
                ? "Нет доступа" : feeds.Status);
            menu.Row(3, "Карта глубины", depthReady ? "Активна" : virtualRoom || mode == 0 || settings[14] <= .5f ? "Выкл" : "Нет данных");
            menu.Row(4, "Трекинг", tracking ? "Активен" : "Нет данных");
            menu.Row(5, "Качество  /  цель", $"{Mathf.RoundToInt(quality * 100)}%  /  {refresh} Гц");
            menu.Row(6, "Память Unity", $"{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} МБ");
            return;
        }
        for (var i = 0; i < MatrixMenu.Rows; i++)
        {
            var key = MatrixMenu.Pages[page, i];
            switch (key)
            {
                case MatrixMenu.Space: menu.Row(i, "Пространство", space); break;
                case MatrixMenu.View: menu.Row(i, "Визуальный режим", Modes[lastMode]); break;
                case MatrixMenu.Look:
                    var profile = settings.Profile;
                    menu.Row(i, "Профиль", profile < 0 ? "Свой" : MatrixSettings.Profiles[profile]);
                    break;
                case MatrixMenu.Reset:
                    menu.Row(i, "Сброс настроек", resetUntil > Time.unscaledTime ? "Подтвердить  [A]" : "[A]");
                    break;
                default:
                    var value = settings.ValueText(key);
                    if (key == 16 && requestedRefresh != refresh) value += "  (цель 72)";
                    menu.Row(i, MatrixSettings.Labels[key], value, key == 14 || key == 16 ? -1 : settings[key],
                        key == 2 ? settings.Tint : null);
                    break;
            }
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused || !overlay) return;
        overlay.enabled = false;
        if (backdropSound) backdropSound.Stop();
        if (passthrough)
        {
            passthrough.hidden = false;
            passthrough.edgeRenderingEnabled = false;
            passthrough.DisableColorMap();
        }
        styled = false;
        PlayerPrefs.Save();
    }
}
