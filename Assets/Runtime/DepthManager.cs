using System.Collections.Generic;
using Meta.XR.EnvironmentDepth;
using UnityEngine;

internal sealed class DepthManager
{
    private static readonly int Reprojection = Shader.PropertyToID("_EnvironmentDepthReprojectionMatrices");
    private readonly EnvironmentDepthManager provider;
    private readonly List<Matrix4x4> matrices = new(2);
    private readonly Matrix4x4[] inverse = new Matrix4x4[2];

    internal DepthManager(GameObject host)
    {
        if (EnvironmentDepthManager.IsSupported)
        {
            var node = new GameObject("Room depth");
            node.transform.SetParent(host.transform, false);
            node.SetActive(false);
            provider = node.AddComponent<EnvironmentDepthManager>();
            provider.OcclusionShadersMode = OcclusionShadersMode.None;
        }
    }

    internal void SetEnabled(bool enabled)
    {
        if (provider && provider.gameObject.activeSelf != enabled) provider.gameObject.SetActive(enabled);
    }

    internal bool UpdateMaterial(Material material)
    {
        if (!provider || !provider.isActiveAndEnabled || !provider.IsDepthAvailable) return false;
        Shader.GetGlobalMatrixArray(Reprojection, matrices);
        if (matrices.Count < 2) return false;
        for (var i = 0; i < 2; i++)
        {
            if (Mathf.Abs(matrices[i].determinant) < 0.000001f) return false;
            inverse[i] = matrices[i].inverse;
        }
        material.SetMatrixArray("_DepthToWorld", inverse);
        material.SetMatrixArray("_WorldToDepth", matrices);
        return true;
    }
}

