using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace RealSenseMarker
{
    /// <summary>
    /// 在后台线程连接 Python TCP 服务端，并且只保留最新一行 NDJSON。
    ///
    /// 后台线程绝不调用 Transform、GameObject、JsonUtility 等 Unity API。
    /// Update 主线程通过 TryConsumeLatestJson 取走最新字符串后再解析和显示。
    /// </summary>
    public sealed class PoseTcpClient : MonoBehaviour
    {
        [Header("Python TCP 服务端")]
        [SerializeField] private string host = "127.0.0.1";
        [SerializeField] private int port = 5005;
        [SerializeField, Min(0.1f)] private float reconnectDelaySeconds = 1f;

        private readonly object stateLock = new object();
        private Thread receiveThread;
        private TcpClient activeClient;
        private volatile bool stopRequested;

        private string latestJson;
        private long latestVersion;
        private long consumedVersion;
        private string status = "尚未启动";

        public string Status
        {
            get
            {
                lock (stateLock)
                {
                    return status;
                }
            }
        }

        private void OnEnable()
        {
            StartReceiver();
        }

        private void OnDisable()
        {
            StopReceiver();
        }

        private void OnDestroy()
        {
            StopReceiver();
        }

        public bool TryConsumeLatestJson(out string json)
        {
            lock (stateLock)
            {
                if (latestJson == null || consumedVersion == latestVersion)
                {
                    json = null;
                    return false;
                }

                json = latestJson;
                consumedVersion = latestVersion;
                return true;
            }
        }

        private void StartReceiver()
        {
            if (receiveThread != null && receiveThread.IsAlive)
            {
                return;
            }

            stopRequested = false;
            receiveThread = new Thread(ReceiveLoop)
            {
                IsBackground = true,
                Name = "RealSense Pose TCP Client"
            };
            receiveThread.Start();
        }

        private void StopReceiver()
        {
            stopRequested = true;

            // ReadLine 正在阻塞时，关闭 Socket 会让后台线程立即离开读取，而不必
            // 等待下一条 Python 消息。这对停止 Play Mode 和场景重载很重要。
            lock (stateLock)
            {
                try
                {
                    activeClient?.Close();
                }
                catch (SocketException)
                {
                    // Socket 已经断开时，关闭失败无需再次处理。
                }
            }

            if (receiveThread != null && receiveThread.IsAlive)
            {
                receiveThread.Join(1500);
            }

            receiveThread = null;
            lock (stateLock)
            {
                activeClient = null;
                status = "已停止";
            }
        }

        private void ReceiveLoop()
        {
            while (!stopRequested)
            {
                SetStatus($"正在连接 {host}:{port}");

                try
                {
                    using (var client = new TcpClient())
                    {
                        client.NoDelay = true;
                        lock (stateLock)
                        {
                            activeClient = client;
                        }

                        client.Connect(host, port);
                        SetStatus($"已连接 {host}:{port}");

                        using (var stream = client.GetStream())
                        using (var reader = new StreamReader(stream, Encoding.UTF8, false, 4096, true))
                        {
                            while (!stopRequested)
                            {
                                var line = reader.ReadLine();
                                if (line == null)
                                {
                                    break;
                                }

                                // 不排队保存历史行，只覆盖为最新行。即使主线程偶尔
                                // 卡顿，恢复后取得的也是最新姿态而不是过期位置。
                                lock (stateLock)
                                {
                                    latestJson = line;
                                    latestVersion++;
                                }
                            }
                        }
                    }
                }
                catch (SocketException exception)
                {
                    if (!stopRequested)
                    {
                        SetStatus($"等待 Python：{exception.SocketErrorCode}");
                    }
                }
                catch (IOException)
                {
                    if (!stopRequested)
                    {
                        SetStatus("连接中断，准备重连");
                    }
                }
                catch (ObjectDisposedException)
                {
                    // OnDisable 主动关闭客户端时会进入这里，这是正常退出路径。
                }
                finally
                {
                    lock (stateLock)
                    {
                        activeClient = null;
                    }
                }

                if (!stopRequested)
                {
                    // 这里位于后台线程，因此使用 System.Math，不调用 Unity 的 Mathf。
                    var delayMilliseconds = Math.Max(
                        100,
                        (int)Math.Round(reconnectDelaySeconds * 1000f));
                    var waited = 0;
                    while (!stopRequested && waited < delayMilliseconds)
                    {
                        Thread.Sleep(50);
                        waited += 50;
                    }
                }
            }
        }

        private void SetStatus(string value)
        {
            lock (stateLock)
            {
                status = value;
            }
        }

        private void OnValidate()
        {
            port = Mathf.Clamp(port, 1, 65535);
            reconnectDelaySeconds = Mathf.Max(0.1f, reconnectDelaySeconds);
        }
    }
}
