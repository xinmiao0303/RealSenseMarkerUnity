using UnityEngine;

namespace RealSenseMarker
{
    /// <summary>
    /// 在 Unity 主线程中解析最新位姿，并平滑驱动指定的 3D Transform。
    /// </summary>
    public sealed class MarkerPoseFollower : MonoBehaviour
    {
        [Header("场景引用")]
        [SerializeField] private PoseTcpClient receiver;
        [SerializeField] private Transform target;

        [Header("跟踪配置")]
        [SerializeField] private int expectedMarkerId = 8;
        [SerializeField, Min(0f)] private float positionSharpness = 20f;
        [SerializeField, Min(0f)] private float rotationSharpness = 15f;
        [SerializeField, Min(0.05f)] private float lostTrackingTimeout = 0.5f;

        [Header("模型修正（按实际模型需要调整）")]
        [SerializeField] private Vector3 positionOffsetMetres = Vector3.zero;
        [SerializeField] private Vector3 rotationOffsetEuler = Vector3.zero;

        private Vector3 desiredPosition;
        private Quaternion desiredRotation = Quaternion.identity;
        private float lastTrackedRealtime = float.NegativeInfinity;
        private bool hasVisiblePose;

        public string TrackingStatus { get; private set; } = "等待第一条位姿";
        public long LastSequence { get; private set; } = -1;
        public float LastReprojectionErrorPixels { get; private set; }

        private void Awake()
        {
            SetTargetVisible(false);
        }

        private void Update()
        {
            ConsumeLatestPacket();

            if (target == null || !hasVisiblePose)
            {
                return;
            }

            if (Time.realtimeSinceStartup - lastTrackedRealtime > lostTrackingTimeout)
            {
                TrackingStatus = $"ID {expectedMarkerId} 丢失超过 {lostTrackingTimeout:F1} 秒";
                SetTargetVisible(false);
                hasVisiblePose = false;
                return;
            }

            // 1-exp(-k*dt) 使平滑速度不依赖帧率。k 越大越紧跟，越小越平滑。
            var positionBlend = 1f - Mathf.Exp(-positionSharpness * Time.unscaledDeltaTime);
            var rotationBlend = 1f - Mathf.Exp(-rotationSharpness * Time.unscaledDeltaTime);
            target.position = Vector3.Lerp(target.position, desiredPosition, positionBlend);
            target.rotation = Quaternion.Slerp(target.rotation, desiredRotation, rotationBlend);
        }

        private void ConsumeLatestPacket()
        {
            if (receiver == null || !receiver.TryConsumeLatestJson(out var json))
            {
                return;
            }

            if (!PosePacket.TryParse(json, out var packet, out var parseError))
            {
                TrackingStatus = parseError;
                return;
            }

            LastSequence = packet.sequence;
            if (packet.marker_id != expectedMarkerId)
            {
                TrackingStatus = $"忽略 Marker ID {packet.marker_id}";
                return;
            }

            if (!packet.tracked)
            {
                TrackingStatus = $"ID {expectedMarkerId} 暂时不可见";
                return;
            }

            if (!PoseCoordinateConverter.TryConvert(
                    packet,
                    out var convertedPosition,
                    out var convertedRotation,
                    out var convertError))
            {
                TrackingStatus = convertError;
                return;
            }

            desiredPosition = convertedPosition + positionOffsetMetres;
            desiredRotation = convertedRotation * Quaternion.Euler(rotationOffsetEuler);
            lastTrackedRealtime = Time.realtimeSinceStartup;
            LastReprojectionErrorPixels = packet.reprojection_error_px;
            TrackingStatus = $"正在跟踪 ID {expectedMarkerId}";

            if (!hasVisiblePose)
            {
                // 第一次出现或长时间丢失后直接跳到新位置，避免从旧位置横穿场景。
                target.position = desiredPosition;
                target.rotation = desiredRotation;
                hasVisiblePose = true;
                SetTargetVisible(true);
            }
        }

        private void SetTargetVisible(bool visible)
        {
            if (target != null && target.gameObject.activeSelf != visible)
            {
                target.gameObject.SetActive(visible);
            }
        }

        private void OnValidate()
        {
            expectedMarkerId = Mathf.Max(0, expectedMarkerId);
            positionSharpness = Mathf.Max(0f, positionSharpness);
            rotationSharpness = Mathf.Max(0f, rotationSharpness);
            lostTrackingTimeout = Mathf.Max(0.05f, lostTrackingTimeout);
        }
    }
}
