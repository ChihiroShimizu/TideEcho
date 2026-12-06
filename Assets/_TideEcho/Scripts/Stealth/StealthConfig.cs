using System;
using UnityEngine;

namespace TideEcho
{
    /// <summary>潜行段里的一条路线：所在区域（多边形，像素坐标扁平数组 x0,y0,x1,y1…）、被抓后封锁的位置。</summary>
    [Serializable]
    public class StealthRoute
    {
        public string id;
        public string label;
        public float[] zone;
        [Tooltip("被抓后在这里拉封锁线：x0,y0,x1,y1（像素）。")]
        public float[] block;
        [Tooltip("在这条路线上被抓时播放的节点。")]
        public string caughtNodeId;
    }

    /// <summary>
    /// 潜行段配置（Resources/Story/stealth_*.json）。坐标全部是地图像素坐标（左上角原点，和 Tools/MapAuthoring 一致）。
    /// </summary>
    [Serializable]
    public class StealthConfig
    {
        public string areaId;
        public string startSpawn;
        [Tooltip("本周目旗标：为真且玩家在该区域时潜行段生效。")]
        public string activeFlag;
        [Tooltip("到达终点（x,y,半径）时播放的节点。")]
        public float[] goal;
        public string goalNodeId;
        [Tooltip("所有路线都被封锁后，下一次被抓播放的节点（强制剧情）。")]
        public string forcedNodeId;
        public StealthRoute[] routes;

        [Header("地形")]
        [Tooltip("礁石滩：不开手电时走得慢、会打滑出声。")]
        public float[] darkZone;
        [Tooltip("旧渔船：跑动时甲板吱呀作响，声音传得很远。")]
        public float[] creakZone;

        [Header("巡查")]
        public string guardPrefab = "Prefabs/NPC/renji_kuga";
        public float[] guardPath;
        public float guardSpeed = 1.3f;
        public float guardPauseSeconds = 1.2f;
        public float viewRange = 3.2f;
        public float viewAngle = 70f;
        [Tooltip("玩家开着手电时，巡查看见他的距离倍数（光很显眼）。")]
        public float flashlightVisibility = 1.6f;
        public float hearRunning = 2.6f;
        public float hearWalking = 0.9f;
        public float creakNoise = 4.2f;
        public float slipNoise = 3.6f;
        [Tooltip("摸黑在礁石滩每走多远打滑一次（单位）。")]
        public float slipEveryUnits = 2.2f;
        public float darkSpeedMultiplier = 0.6f;
    }
}
