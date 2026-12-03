using System.Text;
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
    private readonly StringBuilder menuText = new();
    private readonly FrameTiming[] timing = new FrameTiming[1];
    private CameraFeedManager feeds;
    private DepthManager depth;
    private OVRPassthroughLayer passthrough;
    private Material effect;
    private MeshRenderer overlay;
    private TextMesh menu;
    private Transform menuRoot;
    private AudioSource sound;
    private AudioClip tone;
    private AudioSource backdropSound;
    private AudioClip backdropClip;
    private OVRCameraRig rig;
    private Camera eyeCamera;
    private int mode, lastMode = 1, selected;
    private bool menuOpen, diagnostics, inputLatched, tracking, rgb, depthReady, styled;
    private float transition, phase, quality = 1f, frameTime = 1f / 72f, nextReport;
    private string lastStatus;
    private int requestedRefresh;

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
        CreateMenu();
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

    private void CreateMenu()
    {
        menuRoot = new GameObject("Matrix settings").transform;
        menuRoot.SetParent(transform, false);
        var plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plate.transform.SetParent(menuRoot, false);
        plate.transform.localPosition = Vector3.forward * .01f;
        plate.transform.localScale = new Vector3(.65f, .64f, 1f);
        Destroy(plate.GetComponent<Collider>());
        var background = new Material(Shader.Find("Sprites/Default")) { color = new Color(.015f, .07f, .04f, .94f), renderQueue = 3005 };
        plate.GetComponent<Renderer>().sharedMaterial = background;
        menu = new GameObject("Labels").AddComponent<TextMesh>();
        menu.transform.SetParent(menuRoot, false);
        menu.transform.localPosition = new Vector3(-.29f, .28f, 0);
        menu.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        menu.GetComponent<Renderer>().sharedMaterial = menu.font.material;
        menu.fontSize = 48;
        menu.characterSize = .0032f;
        menu.anchor = TextAnchor.UpperLeft;
        menu.color = new Color(.52f, 1f, .72f);
        menuRoot.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (feeds == null) return;
        tracking = InputDevices.GetDeviceAtXRNode(XRNode.Head).TryGetFeatureValue(CommonUsages.isTracked, out var tracked) && tracked;
        ReadInput();
        var refresh = settings[16] > .5f ? 90 : 72;
        if (requestedRefresh != refresh && OVRManager.display != null &&
            System.Array.Exists(OVRManager.display.displayFrequenciesAvailable ?? System.Array.Empty<float>(),
                available => Mathf.Abs(available - refresh) < 1f))
        {
            requestedRefresh = refresh;
            OVRManager.display.displayFrequency = refresh;
        }
        frameTime = Mathf.Lerp(frameTime, Time.unscaledDeltaTime, .035f);
        FrameTimingManager.CaptureFrameTimings();
        quality = Mathf.MoveTowards(quality, frameTime > 1.10f / refresh ? Mathf.Min(.45f, settings[13]) : settings[13], Time.unscaledDeltaTime * .3f);
        phase += Time.unscaledDeltaTime * Mathf.Lerp(.25f, 8f, settings[8]);
        var enabled = tracking && mode != 0 && Application.isFocused;
        backdropSound.volume = enabled ? settings[15] * .38f : 0f;
        if (backdropSound.volume > .001f)
        {
            if (!backdropSound.isPlaying) backdropSound.Play();
        }
        else if (backdropSound.isPlaying) backdropSound.Stop();
        rgb = enabled && feeds.UpdateMaterial(effect);
        depth.SetEnabled(enabled && settings[14] > .5f);
        if (!enabled || settings[14] <= .5f) depthReady = false;
        var fallback = enabled && !rgb;
        if (fallback != styled)
        {
            styled = fallback;
            passthrough.edgeRenderingEnabled = styled;
            passthrough.edgeColor = new Color(.1f, .5f, .23f, .45f);
            if (styled) passthrough.SetBrightnessContrastSaturation(-.15f, .13f, -.75f);
            else passthrough.DisableColorMap();
        }

        overlay.enabled = enabled;
        if (enabled)
        {
            effect.SetVector("_Surface", new Vector4(settings[0], settings[3], settings[4], settings[5]));
            effect.SetVector("_Rain", new Vector4(settings[1], settings[6], settings[7], settings[9]));
            effect.SetVector("_Style", new Vector4(settings[10], settings[11], settings[12], phase));
            effect.SetColor("_Tint", Color.HSVToRGB(Mathf.Lerp(.36f, .58f, settings[2]), .82f, 1f));
            var scan = OVRInput.Get(OVRInput.Axis1D.SecondaryIndexTrigger) > .5f;
            effect.SetVector("_Pulse", new Vector4(scan ? 1 : 0, Mathf.Clamp01(transition - Time.unscaledTime), 0, 0));
        }

        if (menuOpen) DrawMenu();
        if (Time.unscaledTime >= nextReport)
        {
            nextReport = Time.unscaledTime + 2;
            var status = $"mode={Modes[mode]} RGB={feeds.Status} depth={depthReady} tracking={tracking}";
            if (status != lastStatus) { Debug.Log("MatrixMR: " + status); lastStatus = status; }
        }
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
        if (OVRInput.GetDown(OVRInput.Button.Four))
        {
            SetMode(0);
            SetMenu(false);
            return;
        }
        if (OVRInput.GetDown(OVRInput.Button.Three))
        {
            diagnostics = OVRInput.Get(OVRInput.RawButton.LHandTrigger);
            SetMenu(!menuOpen);
        }
        var stick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
        if (menuOpen)
        {
            if (stick.magnitude < .25f) inputLatched = false;
            if (stick.magnitude > .65f && !inputLatched && !diagnostics)
            {
                inputLatched = true;
                if (Mathf.Abs(stick.y) > Mathf.Abs(stick.x))
                    selected = (selected - (int)Mathf.Sign(stick.y) + MatrixSettings.Labels.Length + 1) %
                        (MatrixSettings.Labels.Length + 1);
                else if (selected < MatrixSettings.Labels.Length) settings.Adjust(selected, Mathf.Sign(stick.x) * .05f);
            }
            if (!diagnostics && selected == MatrixSettings.Labels.Length && OVRInput.GetDown(OVRInput.Button.One))
                settings.Reset();
            return;
        }
        if (OVRInput.GetDown(OVRInput.Button.One)) SetMode(mode == 0 ? lastMode : 0);
        if (OVRInput.GetDown(OVRInput.Button.Two)) SetMode((mode + 1) % Modes.Length);
        if (mode == 0) return;
        var intensity = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick).y;
        if (Mathf.Abs(intensity) > .25f) settings.Adjust(3, intensity * Time.unscaledDeltaTime * .4f);
        if (Mathf.Abs(stick.y) > .25f) settings.Adjust(8, stick.y * Time.unscaledDeltaTime * .4f);
        if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger)) PlayTone();
    }

    private void SetMode(int next)
    {
        mode = next;
        if (next != 0)
        {
            lastMode = next;
            feeds.RequestAccess();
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
        menuOpen = open;
        menuRoot.gameObject.SetActive(open);
        if (!open) { PlayerPrefs.Save(); return; }
        var head = rig.centerEyeAnchor;
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        menuRoot.SetPositionAndRotation(head.position + forward * .9f, Quaternion.LookRotation(forward));
    }

    private void DrawMenu()
    {
        menuText.Clear().AppendLine("<b>MATRIX MR</b>").AppendLine(Modes[mode]).AppendLine();
        if (diagnostics)
        {
            FrameTimingManager.GetLatestTimings(1, timing);
            menuText.AppendLine($"Кадры: {1f / frameTime:F1} FPS")
                .AppendLine($"CPU {timing[0].cpuFrameTime:F1} мс   GPU {timing[0].gpuFrameTime:F1} мс")
                .AppendLine($"RGB: {feeds.Status}   Доступ: {Permission.HasUserAuthorizedPermission(CameraFeedManager.PermissionName)}")
                .AppendLine($"Глубина: {depthReady}   Трекинг: {tracking}")
                .AppendLine($"Качество: {quality:P0}   Память: {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} МБ")
                .AppendLine(lastStatus);
        }
        else
        {
            for (var i = 0; i < MatrixSettings.Labels.Length; i++)
                menuText.AppendLine($"{(selected == i ? "▸" : " ")}  {MatrixSettings.Labels[i]}   {settings[i]:P0}");
            menuText.AppendLine(selected == MatrixSettings.Labels.Length ? "▸  Сбросить  [A]" : "    Сбросить");
        }
        menuText.AppendLine().Append("X закрыть     Y обычный вид");
        var text = menuText.ToString();
        if (menu.text != text) menu.text = text;
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused || !overlay) return;
        overlay.enabled = false;
        if (backdropSound) backdropSound.Stop();
        if (passthrough)
        {
            passthrough.edgeRenderingEnabled = false;
            passthrough.DisableColorMap();
        }
        styled = false;
        PlayerPrefs.Save();
    }
}



