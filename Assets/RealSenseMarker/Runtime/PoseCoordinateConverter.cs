using UnityEngine;

namespace RealSenseMarker
{
    /// <summary>
    /// 将 Python 的桌面右手坐标转换成 Unity 场景坐标。
    ///
    /// Python 桌面：+X 向标定板右方，+Y 向标定板上方，+Z 离开桌面。
    /// Unity 场景：+X 向右，+Y 向上，+Z 向前。
    ///
    /// 本项目采用：Unity(x,y,z) = Table(x,z,y)。最后再把毫米除以 1000
    /// 变成 Unity 米。因此 Python +X/+Y/+Z 分别对应 Unity +X/+Z/+Y，
    /// 三个正方向在画面中都保持为正。
    /// </summary>
    public static class PoseCoordinateConverter
    {
        private const float MillimetresPerMetre = 1000f;

        public static Vector3 TableMillimetresToUnityMetres(float[] tablePositionMm)
        {
            return new Vector3(
                tablePositionMm[0] / MillimetresPerMetre,
                tablePositionMm[2] / MillimetresPerMetre,
                tablePositionMm[1] / MillimetresPerMetre);
        }

        public static Vector3 TableVectorToUnity(Vector3 tableVector)
        {
            return new Vector3(tableVector.x, tableVector.z, tableVector.y);
        }

        /// <summary>
        /// 从 Python 的行优先 3×3 矩阵建立 Unity Quaternion。
        ///
        /// 位置轴交换矩阵记为 C：Table(x,y,z) -> Unity(x,z,y)。跨坐标系
        /// 转换旋转时，不能只做 C×R；必须同时转换世界坐标和 Marker 局部坐标：
        ///
        ///     R_unity = C × R_table × C^-1
        ///
        /// 这里 C 只交换 Y/Z，所以 C^-1=C。Unity 局部 X/Y/Z 分别代表
        /// Marker 局部 X/Z/Y；这也让默认 Panel 能平放在 Unity XZ 桌面上。
        /// </summary>
        public static bool TryTableRotationToUnity(
            float[] rowMajor,
            out Quaternion unityRotation,
            out string error)
        {
            unityRotation = Quaternion.identity;
            error = string.Empty;

            if (rowMajor == null || rowMajor.Length != 9)
            {
                error = "旋转矩阵必须包含 9 个数字";
                return false;
            }

            var markerXTable = new Vector3(rowMajor[0], rowMajor[3], rowMajor[6]);
            var markerYTable = new Vector3(rowMajor[1], rowMajor[4], rowMajor[7]);
            var markerZTable = new Vector3(rowMajor[2], rowMajor[5], rowMajor[8]);

            if (!IsUsableAxis(markerXTable) || !IsUsableAxis(markerYTable) || !IsUsableAxis(markerZTable))
            {
                error = "旋转矩阵包含长度接近 0 的轴";
                return false;
            }

            markerXTable.Normalize();
            markerYTable.Normalize();
            markerZTable.Normalize();

            // 正常旋转矩阵的各轴应互相垂直。如果数据严重损坏，不应把它交给
            // Quaternion.LookRotation，否则 Panel 会突然跳到不可解释的角度。
            if (Mathf.Abs(Vector3.Dot(markerXTable, markerYTable)) > 0.2f
                || Mathf.Abs(Vector3.Dot(markerXTable, markerZTable)) > 0.2f
                || Mathf.Abs(Vector3.Dot(markerYTable, markerZTable)) > 0.2f)
            {
                error = "旋转矩阵的三个轴不互相垂直";
                return false;
            }

            var handedness = Vector3.Dot(Vector3.Cross(markerXTable, markerYTable), markerZTable);
            if (handedness < 0.8f)
            {
                error = "旋转矩阵不是有效右手旋转";
                return false;
            }

            // C×R×C^-1 的三列：
            // Unity 局部 +X <- Marker +X；
            // Unity 局部 +Y <- Marker +Z（Marker 正面法线）；
            // Unity 局部 +Z <- Marker +Y（Marker 图案上方）。
            var unityRight = TableVectorToUnity(markerXTable).normalized;
            var unityUp = TableVectorToUnity(markerZTable).normalized;
            var unityForward = TableVectorToUnity(markerYTable).normalized;

            // LookRotation 由 Unity 局部 +Z（forward）和 +Y（up）建立 Quaternion。
            // unityRight 不直接传入，但前面的正交与手性检查保证三轴一致。
            unityRotation = Quaternion.LookRotation(unityForward, unityUp);

            // 额外核对 LookRotation 得到的局部 +X 与理论结果相同。若不一致，
            // 说明输入矩阵或坐标约定发生了变化，拒绝输出错误姿态。
            if (Vector3.Dot(unityRotation * Vector3.right, unityRight) < 0.8f)
            {
                error = "坐标转换后的旋转手性不一致";
                unityRotation = Quaternion.identity;
                return false;
            }
            return true;
        }

        public static bool TryConvert(
            PosePacket packet,
            out Vector3 unityPosition,
            out Quaternion unityRotation,
            out string error)
        {
            unityPosition = Vector3.zero;
            unityRotation = Quaternion.identity;
            error = string.Empty;

            if (packet == null || !packet.tracked)
            {
                error = "当前没有有效跟踪位姿";
                return false;
            }

            if (packet.position_mm == null || packet.position_mm.Length != 3)
            {
                error = "位置数组格式错误";
                return false;
            }

            unityPosition = TableMillimetresToUnityMetres(packet.position_mm);
            return TryTableRotationToUnity(packet.rotation_row_major, out unityRotation, out error);
        }

        private static bool IsUsableAxis(Vector3 axis)
        {
            return axis.sqrMagnitude > 0.25f && axis.sqrMagnitude < 2.25f;
        }
    }
}
