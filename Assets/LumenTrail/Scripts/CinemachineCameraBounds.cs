using Cinemachine;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// Cinemachine 扩展：把相机中心限制在原 CameraRig 的 minX/maxX/minY/maxY 矩形内。
    /// 在 Body 阶段之后、Noise 阶段之前钳制，所以震屏偏移不会被边界裁掉。
    /// 用来替代原来 CameraRig.LateUpdate 里的 Mathf.Clamp 逻辑。
    /// </summary>
    public class CinemachineCameraBounds : CinemachineExtension
    {
        public float minX = -8f, maxX = 50f;
        public float minY = 3f, maxY = 24f;

        protected override void PostPipelineStageCallback(
            CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage,
            ref CameraState state,
            float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Body) return;

            var p = state.CorrectedPosition;
            var clamped = new Vector3(
                Mathf.Clamp(p.x, minX, maxX),
                Mathf.Clamp(p.y, minY, maxY),
                p.z);
            state.PositionCorrection += clamped - p;
        }
    }
}
