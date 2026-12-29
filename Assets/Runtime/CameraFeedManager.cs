using Meta.XR;
using UnityEngine;
using UnityEngine.Android;

internal sealed class CameraFeedManager
{
    internal const string PermissionName = "horizonos.permission.HEADSET_CAMERA";
    private readonly PassthroughCameraAccess[] cameras = new PassthroughCameraAccess[2];

    internal CameraFeedManager(GameObject host)
    {
        if (!PassthroughCameraAccess.IsSupported) return;
        for (var i = 0; i < cameras.Length; i++)
        {
            var node = new GameObject(i == 0 ? "Left RGB" : "Right RGB");
            node.transform.SetParent(host.transform, false);
            node.SetActive(false);
            var feed = node.AddComponent<PassthroughCameraAccess>();
            feed.CameraPosition = (PassthroughCameraAccess.CameraPositionType)i;
            feed.RequestedResolution = new Vector2Int(1024, 768);
            feed.MaxFramerate = 30;
            cameras[i] = feed;
        }
    }

    private bool requested, depthRequested, depthWanted, waitingForCamera, active;

    internal void RequestAccess(bool wantDepth)
    {
        depthWanted = wantDepth;
        if (waitingForCamera) return;
        if (!requested && cameras[0] && !Permission.HasUserAuthorizedPermission(PermissionName))
        {
            requested = waitingForCamera = true;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += CameraAnswered;
            callbacks.PermissionDenied += CameraAnswered;
            Permission.RequestUserPermission(PermissionName, callbacks);
        }
        else RequestDepth();
    }

    private void CameraAnswered(string permission)
    {
        waitingForCamera = false;
        RequestDepth();
    }

    private void RequestDepth()
    {
        if (depthWanted && !depthRequested && !Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission))
        {
            depthRequested = true;
            Permission.RequestUserPermission(OVRPermissionsRequester.ScenePermission);
        }
    }

    internal void SetEnabled(bool enabled)
    {
        if (!cameras[0] || enabled == active) return;
        if (enabled && !Permission.HasUserAuthorizedPermission(PermissionName)) return;
        active = enabled;
        foreach (var feed in cameras)
        {
            if (enabled) feed.enabled = true;
            feed.gameObject.SetActive(enabled);
        }
    }

    internal bool UpdateMaterial(Material material)
    {
        if (!cameras[0] || !cameras[0].IsPlaying || !cameras[1].IsPlaying) return false;
        return Bind(material, cameras[0], "_Left") && Bind(material, cameras[1], "_Right");
    }

    private static bool Bind(Material material, PassthroughCameraAccess feed, string prefix)
    {
        var texture = feed.GetTexture();
        var size = feed.CurrentResolution;
        if (!texture || size.x <= 0 || size.y <= 0) return false;
        var pose = feed.GetCameraPose();
        var origin = feed.WorldToViewportPoint(pose.position + pose.rotation * Vector3.forward, pose);
        var diagonal = feed.WorldToViewportPoint(pose.position + pose.rotation * new Vector3(1, 1, 1), pose);
        material.SetTexture(prefix + "Rgb", texture);
        material.SetMatrix(prefix + "View", Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one).inverse);
        material.SetVector(prefix + "Lens", new Vector4(diagonal.x - origin.x, diagonal.y - origin.y, origin.x, origin.y));
        material.SetVector(prefix + "Pixel", new Vector4(1f / size.x, 1f / size.y, 0, 0));
        return true;
    }

    internal string Status => !cameras[0] ? "недоступно" : !active ? "выкл" :
        cameras[0].IsPlaying && cameras[1].IsPlaying ? cameras[0].CurrentResolution.ToString() : "нет сигнала";
}


