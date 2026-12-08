using System;
using UnityEngine;

namespace AccessMaze
{
    [CreateAssetMenu(menuName = "权限迷城/隔离关素材集", fileName = "IsolationArtSet")]
    public sealed class IsolationArtSet : ScriptableObject
    {
        [Tooltip("运行、暂停、只读、警报")]
        public Sprite[] Camera = Array.Empty<Sprite>();
        [Tooltip("在线、传输、离线、警报")]
        public Sprite[] Gateway = Array.Empty<Sprite>();
        [Tooltip("接通、断开")]
        public Sprite[] Relay = Array.Empty<Sprite>();
        [Tooltip("待机、接收、警戒、离线")]
        public Sprite[] Controller = Array.Empty<Sprite>();
        [Tooltip("关闭、半开、开启、封锁")]
        public Sprite[] Door = Array.Empty<Sprite>();
        [Tooltip("门框北侧、南侧与活动门板的四种状态切片")]
        public Sprite[] DoorNorthFrames = Array.Empty<Sprite>();
        public Sprite[] DoorSouthFrames = Array.Empty<Sprite>();
        public Sprite[] DoorPanelFrames = Array.Empty<Sprite>();
        [Tooltip("待接入、已接入、注册、离线")]
        public Sprite[] Maintenance = Array.Empty<Sprite>();
        [Tooltip("等待、上传、完成、断电")]
        public Sprite[] Data = Array.Empty<Sprite>();
        [Tooltip("未激活、激活")]
        public Sprite[] Exit = Array.Empty<Sprite>();
        [Tooltip("门禁、摄像头、维修机器人、维护终端、网关、中继、控制器、数据终端、安保机器人")]
        public Sprite[] DeviceIcons = Array.Empty<Sprite>();
        [Tooltip("可授权、已授权、释放中、离线、只读、警报、交互、上传、供电、噪声、检查点、出口")]
        public Sprite[] StatusIcons = Array.Empty<Sprite>();
        [Tooltip("普通、悬停、按下、禁用、信息面板、警报面板；使用九宫格绘制")]
        public Sprite[] Buttons = Array.Empty<Sprite>();
        [Tooltip("任务条、空槽、占用槽、事件条、轨道、蓝条、黄条、红条；彩色整条包含边框")]
        public Sprite[] Hud = Array.Empty<Sprite>();
        [Tooltip("蓝、黄、红的纯填充内芯，可用于水平填充图像")]
        public Sprite[] HudFills = Array.Empty<Sprite>();
        [Tooltip("带边框的空进度轨道，与 Hud 第五项相同")]
        public Sprite HudTrack;
        [Tooltip("聚集、亮起、扩散、消退；四帧共享画布和中心轴心")]
        public Sprite[] Pulse = Array.Empty<Sprite>();
        [Tooltip("上箭头、右箭头、警戒条、维护区、停靠十字、检查点、供电、出口")]
        public Sprite[] Decals = Array.Empty<Sprite>();
        [Tooltip("按原图从左到右、从上到下的十六块墙体模块")]
        public Sprite[] Walls = Array.Empty<Sprite>();
        [Tooltip("横、竖、右下角、左下角、右上角、左上角、T上、T下、T左、T右、十字、断接、端上、端下、端左、端右")]
        public Sprite[] Conduits = Array.Empty<Sprite>();
        public Sprite Floor;
        public Sprite ServerRack;
        public Sprite PowerCabinet;
    }
}
