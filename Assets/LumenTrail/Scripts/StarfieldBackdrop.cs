using UnityEngine;
using UnityEngine.Rendering;

namespace LumenTrail
{
    /// <summary>
    /// 星空背景：在主相机前挂一块覆盖视野的 Quad，用 Backdrop 着色器做渐变 + 星点。
    /// 只做视觉装饰，不影响任何玩法；找不到材质时自动跳过。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class StarfieldBackdrop : MonoBehaviour
    {
        Camera cam;
        Transform quad;
        Material mat;

        void Start()
        {
            cam = GetComponent<Camera>();
            mat = LumenFx.Backdrop;
            if (cam == null || mat == null) { enabled = false; return; }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "StarfieldBackdrop";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            // 相机在 z=-10，关卡在 z=0：把背景放在相机前方 25 单位处（z=15），完全在视野后面
            go.transform.localPosition = new Vector3(0f, 0f, 25f);
            go.transform.localRotation = Quaternion.identity;

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.sortingOrder = -1000;

            quad = go.transform;
            Fit();
        }

        void LateUpdate()
        {
            if (cam == null || quad == null) return;
            Fit();
        }

        void Fit()
        {
            if (cam.orthographic)
            {
                var h = cam.orthographicSize * 2f * 1.08f;
                var w = h * cam.aspect;
                quad.localScale = new Vector3(w, h, 1f);
            }
            else
            {
                var h = 2f * 25f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f;
                quad.localScale = new Vector3(h * cam.aspect, h, 1f);
            }
        }
    }
}
