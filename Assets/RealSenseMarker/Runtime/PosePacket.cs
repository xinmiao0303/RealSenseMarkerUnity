using System;
using UnityEngine;

namespace RealSenseMarker
{
    /// <summary>
    /// Python 每行 NDJSON 对应的数据结构。
    ///
    /// 字段必须保持 public，Unity 的 JsonUtility 才能直接填充它们。这个类只是
    /// 网络数据载体，不拥有 Socket，也不会直接修改场景中的 Transform。
    /// </summary>
    [Serializable]
    public sealed class PosePacket
    {
        public int protocol_version;
        public long sequence;
        public long timestamp_ms;
        public int marker_id;
        public bool tracked;
        public float[] position_mm;
        public float[] rotation_row_major;
        public float reprojection_error_px;

        public static bool TryParse(string json, out PosePacket packet, out string error)
        {
            packet = null;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "收到空的 TCP 消息";
                return false;
            }

            try
            {
                packet = JsonUtility.FromJson<PosePacket>(json);
            }
            catch (Exception exception)
            {
                error = $"JSON 解析失败：{exception.Message}";
                return false;
            }

            if (packet == null)
            {
                error = "JSON 没有生成 PosePacket";
                return false;
            }

            if (packet.protocol_version != 1)
            {
                error = $"不支持协议版本 {packet.protocol_version}";
                return false;
            }

            // tracked=false 消息故意不包含位置和旋转，它只负责通知目标丢失。
            if (!packet.tracked)
            {
                return true;
            }

            if (packet.position_mm == null || packet.position_mm.Length != 3)
            {
                error = "position_mm 必须包含 3 个数字";
                return false;
            }

            if (packet.rotation_row_major == null || packet.rotation_row_major.Length != 9)
            {
                error = "rotation_row_major 必须包含 9 个数字";
                return false;
            }

            for (var index = 0; index < packet.position_mm.Length; index++)
            {
                if (!IsFinite(packet.position_mm[index]))
                {
                    error = "position_mm 中出现 NaN 或无穷大";
                    return false;
                }
            }

            for (var index = 0; index < packet.rotation_row_major.Length; index++)
            {
                if (!IsFinite(packet.rotation_row_major[index]))
                {
                    error = "rotation_row_major 中出现 NaN 或无穷大";
                    return false;
                }
            }

            if (!IsFinite(packet.reprojection_error_px) || packet.reprojection_error_px < 0f)
            {
                error = "reprojection_error_px 无效";
                return false;
            }

            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
