# RealSense Marker Unity 接收端

这个工程使用 Unity `2022.3.62f3`，接收 Python 第 8 关发送的 ID 8 桌面位姿。

## 最短运行顺序

1. 固定 D405，用 ChArUco 板完成 Python 第 7 关标定。
2. 移走标定板，不要再移动相机。
3. 在 PowerShell 运行：

   ```powershell
   cd "D:\Python Project\Python-RealSense-Test\RealSenseMarker"
   & "D:\tools\Python38\python.exe" 08_marker_pose_tcp_server.py
   ```

4. 在 Unity 打开 `Assets/RealSenseMarker/Scenes/RealSenseMarkerDemo.unity`。
5. 点击 Play。左上角应显示 TCP 已连接和“正在跟踪 ID 8”。

## 三个运行组件的关系

- `PoseTcpClient`：后台线程连接 `127.0.0.1:5005`，只保存最新一行 JSON。
- `PoseCoordinateConverter`：把桌面毫米和旋转矩阵转换为 Unity 米与 Quaternion。
- `MarkerPoseFollower`：在 Unity 主线程中平滑移动/旋转 `Tracked Panel`。

后台线程不会调用 Unity API。退出 Play Mode、禁用物体或切换场景时，
`PoseTcpClient` 会关闭 Socket 并等待接收线程结束。

## 坐标关系

Python 桌面坐标：

- +X：标定板右方；
- +Y：标定板上方；
- +Z：离开桌面；
- 单位：毫米。

Unity 使用：

```text
Unity(x,y,z) = Table(x,z,y) / 1000
```

对应关系是：Python `+X → Unity +X`、Python `+Y → Unity +Z`、
Python `+Z → Unity +Y`。三个正方向都保持为正，桌面成为 Unity 的 XZ 水平面。

旋转不能只交换一次轴。程序使用完整的基变换：

```text
R_unity = C × R_table × C⁻¹
```

其中 `C` 是 Y/Z 轴交换矩阵。这样位置和旋转使用同一坐标约定。

## Inspector 可调参数

选中 `RealSense Tracking System`：

- Host / Port：默认 `127.0.0.1:5005`；
- Position Sharpness：位置跟随速度，默认 20；
- Rotation Sharpness：旋转跟随速度，默认 15；
- Lost Tracking Timeout：丢失 0.5 秒后隐藏；
- Position Offset Metres：给模型增加 Unity 米偏移；
- Rotation Offset Euler：模型自身正面方向不同的时候修正欧拉角。

如果换成自己的模型，只需把 `MarkerPoseFollower` 的 Target 指向新模型。
不要把 Target 指向 `RealSense Tracking System` 自己，否则隐藏目标时也会把接收端关闭。
