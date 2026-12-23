using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Game.Presentation.Net
{
    /// <summary>
    /// اتصال WebSocket لنسخة الويب (jslib في Plugins/WebGL/NetSocket.jslib). على غير الويب ما يشتغل (الحالة Closed).
    /// الرسايل تنقرأ بالدور كل إطار (TryReceive)، فما فيه نداءات من المتصفح وسط المحاكاة.
    /// </summary>
    public sealed class WebSocketLink : IDisposable
    {
        public enum LinkState { Connecting = 0, Open = 1, Closed = 2 }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int NetSocket_Connect(string url);
        [DllImport("__Internal")] private static extern int NetSocket_State(int id);
        [DllImport("__Internal")] private static extern int NetSocket_Send(int id, byte[] data, int length);
        [DllImport("__Internal")] private static extern int NetSocket_Recv(int id, byte[] buffer, int max);
        [DllImport("__Internal")] private static extern void NetSocket_Close(int id);
#endif

        private int _id = -1;

        /// <summary>url نسبي مثل "/ws?room=abc" يتصل بنفس الموقع اللي فتح اللعبة.</summary>
        public WebSocketLink(string url)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            _id = NetSocket_Connect(url);
#else
            Debug.LogWarning("WebSocketLink: online works only in the web build for now");
#endif
        }

        public LinkState State
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return _id < 0 ? LinkState.Closed : (LinkState)NetSocket_State(_id);
#else
                return LinkState.Closed;
#endif
            }
        }

        public bool Send(byte[] data, int length)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return _id >= 0 && NetSocket_Send(_id, data, length) == 1;
#else
            return false;
#endif
        }

        /// <summary>أول رسالة وصلت (طولها في length). false = ما فيه رسايل.</summary>
        public bool TryReceive(byte[] buffer, out int length)
        {
            length = 0;
#if UNITY_WEBGL && !UNITY_EDITOR
            while (_id >= 0)
            {
                int n = NetSocket_Recv(_id, buffer, buffer.Length);
                if (n == 0) return false;
                if (n < 0) continue;   // أكبر من اللازم: نرميها (ما نثق في الطرف الثاني)
                length = n;
                return true;
            }
#endif
            return false;
        }

        public void Dispose()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_id >= 0) NetSocket_Close(_id);
#endif
            _id = -1;
        }
    }
}
