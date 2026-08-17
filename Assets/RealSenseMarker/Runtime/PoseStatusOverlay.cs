using UnityEngine;

namespace RealSenseMarker
{
    /// <summary>
    /// 不依赖 TextMeshPro 的教学状态面板，只用于演示场景观察连接和跟踪状态。
    /// </summary>
    public sealed class PoseStatusOverlay : MonoBehaviour
    {
        [SerializeField] private PoseTcpClient receiver;
        [SerializeField] private MarkerPoseFollower follower;

        private void OnGUI()
        {
            const float width = 470f;
            const float height = 112f;
            var area = new Rect(14f, 14f, width, height);
            GUI.Box(area, "RealSense Marker → Unity");

            var connection = receiver != null ? receiver.Status : "未指定 PoseTcpClient";
            var tracking = follower != null ? follower.TrackingStatus : "未指定 MarkerPoseFollower";
            var sequence = follower != null ? follower.LastSequence : -1;
            var error = follower != null ? follower.LastReprojectionErrorPixels : 0f;

            GUI.Label(new Rect(28f, 42f, width - 28f, 22f), $"TCP：{connection}");
            GUI.Label(new Rect(28f, 64f, width - 28f, 22f), $"跟踪：{tracking}");
            GUI.Label(new Rect(28f, 86f, width - 28f, 22f), $"序号：{sequence}    重投影误差：{error:F3} px");
        }
    }
}
