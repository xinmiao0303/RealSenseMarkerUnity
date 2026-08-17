using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RealSenseMarker.Editor
{
    /// <summary>
    /// 由 Unity 自己创建演示场景和材质，避免手写 .unity YAML 和 GUID。
    /// 可从菜单 RealSense Marker/Rebuild Demo Scene 再次生成。
    /// </summary>
    public static class RealSenseDemoSceneBuilder
    {
        private const string RootFolder = "Assets/RealSenseMarker";
        private const string MaterialFolder = RootFolder + "/Materials";
        private const string SceneFolder = RootFolder + "/Scenes";
        private const string ScenePath = SceneFolder + "/RealSenseMarkerDemo.unity";

        [MenuItem("RealSense Marker/Rebuild Demo Scene")]
        public static void Build()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder(SceneFolder);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var tableMaterial = GetOrCreateMaterial("Table", new Color(0.18f, 0.20f, 0.22f));
            var panelMaterial = GetOrCreateMaterial("TrackedPanel", new Color(0.05f, 0.75f, 0.95f));
            var panelTopMaterial = GetOrCreateMaterial("PanelTop", new Color(1f, 0.32f, 0.08f));
            var redMaterial = GetOrCreateMaterial("AxisX", new Color(0.9f, 0.1f, 0.1f));
            var greenMaterial = GetOrCreateMaterial("AxisY", new Color(0.1f, 0.85f, 0.2f));
            var blueMaterial = GetOrCreateMaterial("AxisZ", new Color(0.1f, 0.35f, 1f));

            CreateCamera();
            CreateLight();
            CreateTable(tableMaterial);
            CreateOriginAxes(redMaterial, greenMaterial, blueMaterial);
            var trackedPanel = CreateTrackedPanel(panelMaterial, panelTopMaterial);
            var system = CreateTrackingSystem(trackedPanel.transform);

            Selection.activeGameObject = system;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"RealSense Marker 演示场景已生成：{ScenePath}");
        }

        private static void CreateCamera()
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.065f, 0.08f);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 20f;

            cameraObject.transform.position = new Vector3(0.36f, 0.34f, 0.42f);
            cameraObject.transform.LookAt(new Vector3(0f, 0.03f, 0f));
        }

        private static void CreateLight()
        {
            var lightObject = new GameObject("Directional Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static void CreateTable(Material material)
        {
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Table Plane (XY table mapped to Unity XZ)";
            table.transform.position = new Vector3(0f, -0.008f, 0f);
            table.transform.localScale = new Vector3(0.6f, 0.015f, 0.6f);
            table.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(table.GetComponent<Collider>());
        }

        private static void CreateOriginAxes(Material xMaterial, Material yMaterial, Material zMaterial)
        {
            var root = new GameObject("Table Origin and Axes");

            // Table +X -> Unity +X（红色）。
            CreateAxisCube(root.transform, "Table +X", new Vector3(0.075f, 0.004f, 0f), new Vector3(0.15f, 0.008f, 0.008f), xMaterial);

            // Table +Y -> Unity +Z（绿色）。三个桌面正方向现在都映射到 Unity 正方向。
            CreateAxisCube(root.transform, "Table +Y", new Vector3(0f, 0.004f, 0.075f), new Vector3(0.008f, 0.008f, 0.15f), yMaterial);

            // Table +Z -> Unity +Y（蓝色）。
            CreateAxisCube(root.transform, "Table +Z", new Vector3(0f, 0.075f, 0f), new Vector3(0.008f, 0.15f, 0.008f), zMaterial);
        }

        private static void CreateAxisCube(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 scale,
            Material material)
        {
            var axis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            axis.name = name;
            axis.transform.SetParent(parent, false);
            axis.transform.localPosition = position;
            axis.transform.localScale = scale;
            axis.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(axis.GetComponent<Collider>());
        }

        private static GameObject CreateTrackedPanel(Material panelMaterial, Material topMaterial)
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Tracked Panel (ID 8 - 80 mm)";

            // 坐标转换后，Unity 局部 X/Z 对应 Marker 图案的 X/Y，Unity 局部 +Y
            // 对应 Marker 正面法线。因此 Cube 在 XZ 平面做成 80×80 mm，Y 厚 3 mm。
            panel.transform.localScale = new Vector3(0.08f, 0.003f, 0.08f);
            panel.GetComponent<Renderer>().sharedMaterial = panelMaterial;
            Object.DestroyImmediate(panel.GetComponent<Collider>());

            // 顶部橙色短条让旋转方向肉眼可见；它代表 Marker 图案的“上方”。
            var topIndicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
            topIndicator.name = "Marker Top Indicator";
            topIndicator.transform.SetParent(panel.transform, false);
            topIndicator.transform.localPosition = new Vector3(0f, 0.58f, 0.34f);
            topIndicator.transform.localScale = new Vector3(0.65f, 0.16f, 0.12f);
            topIndicator.GetComponent<Renderer>().sharedMaterial = topMaterial;
            Object.DestroyImmediate(topIndicator.GetComponent<Collider>());

            return panel;
        }

        private static GameObject CreateTrackingSystem(Transform target)
        {
            var system = new GameObject("RealSense Tracking System");
            var receiver = system.AddComponent<PoseTcpClient>();
            var follower = system.AddComponent<MarkerPoseFollower>();
            var overlay = system.AddComponent<PoseStatusOverlay>();

            var followerSerialized = new SerializedObject(follower);
            followerSerialized.FindProperty("receiver").objectReferenceValue = receiver;
            followerSerialized.FindProperty("target").objectReferenceValue = target;
            followerSerialized.FindProperty("expectedMarkerId").intValue = 8;
            followerSerialized.FindProperty("positionSharpness").floatValue = 20f;
            followerSerialized.FindProperty("rotationSharpness").floatValue = 15f;
            followerSerialized.FindProperty("lostTrackingTimeout").floatValue = 0.5f;
            followerSerialized.ApplyModifiedPropertiesWithoutUndo();

            var overlaySerialized = new SerializedObject(overlay);
            overlaySerialized.FindProperty("receiver").objectReferenceValue = receiver;
            overlaySerialized.FindProperty("follower").objectReferenceValue = follower;
            overlaySerialized.ApplyModifiedPropertiesWithoutUndo();

            return system;
        }

        private static Material GetOrCreateMaterial(string name, Color color)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.color = color;
                EditorUtility.SetDirty(existing);
                return existing;
            }

            var shader = Shader.Find("Standard");
            if (shader == null)
            {
                throw new InvalidDataException("找不到 Unity 内置 Standard Shader。");
            }

            var material = new Material(shader)
            {
                name = name,
                color = color
            };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            var current = parts[0];
            for (var index = 1; index < parts.Length; index++)
            {
                var next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[index]);
                }
                current = next;
            }
        }
    }
}
