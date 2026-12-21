using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Miscalculation.Motion.Card;
using UnityEngine;

namespace Miscalculation.BattleUI
{
    [Serializable]
    public sealed class BattlePreset
    {
        public const string Version = "1.0.50";
        public const string Algorithm = "battle-table-v1";
        public int schemaVersion = 1;
        public string motionVersion = Version;
        public string algorithmVersion = Algorithm;
        public float hover = 80, press = 60, release = 100, cardColor = 120, point = 175, underline = 190;
        public float resource = 260;
        public float statTextDuration=297, statTextHold=133, statTextRise=30;
        public float damageTextDuration=336, damageTextHold=84, damageTextScale=2f;
        public float open = 145, close = 155, spark = 70, flameRise = 135, flameFps = 12, warm = .79f, warmFall = 110;
        public const int MaxSparkTimeMs = 760, MaxSparkSpreadPx = 220;
        public const float MaxSparkStrength = 2.5f, MaxShadowStrength = .90f;
        public float sparkFlight = 365, sparkSpread = 142, sparkStrength = 1.25f;
        public float shadowInterval = 12, shadowDuration = 1700, shadowStrength = .52f;
        public float iceInterval = 8, iceDuration = 3200, iceTravel = 7;
        public float circleDuration = 720, circleWidth = 2.5f, circleFeather = 1.15f, circleTaper = 18, circlePadX = 5, circlePadY = 5;
        public string circleColor = "#690A0E";
        public CardMotionProfile deal = new CardMotionProfile();

        public static BattlePreset CreateFactory()
        {
            var preset = new BattlePreset
            {
                statTextDuration = 300,
                statTextHold = 300,
                damageTextDuration = 360,
                damageTextHold = 300,
                damageTextScale = 3,
                warm = 1,
                sparkFlight = 360,
                sparkSpread = 90,
                sparkStrength = 1.5f,
                shadowInterval = 30,
                shadowStrength = 0.9f,
                iceInterval = 9,
                iceTravel = 9,
                circleDuration = 600,
                circleWidth = 3,
                circleFeather = 0.5f,
                circleTaper = 30,
                circlePadX = 0,
                circlePadY = 0
            };
            preset.deal.draw.anticipationMs = 90;
            preset.deal.draw.liftPx = 60;
            preset.deal.flight.durationMs = 300;
            preset.deal.flight.arcPx = 90;
            preset.deal.flight.lateralPx = 30;
            preset.deal.flight.startRotationDeg = 9;
            preset.deal.flight.spinDeg = 9;
            preset.deal.flight.startScale = 0.9f;
            preset.deal.land.durationMs = 300;
            preset.deal.land.squashX = 0.9f;
            preset.deal.land.squashY = 1.06f;
            preset.deal.land.slidePx = 30;
            preset.deal.land.scatterXPx = 9;
            preset.deal.land.scatterYPx = 6;
            preset.deal.land.rotationJitterDeg = 3;
            preset.deal.land.impactHoldMs = 10;
            preset.deal.flip.durationMs = 210;
            preset.deal.flip.midpointHoldMs = 20;
            preset.deal.flip.flightStart = 0.6f;
            preset.deal.sequence.dealGapMs = 90;
            return preset;
        }

        public static bool TryRead(string json, out BattlePreset preset, out string issue)
        {
            preset = null;
            issue = "参数文件或版本不匹配";
            if (string.IsNullOrWhiteSpace(json) || json.Length > 128000 || !json.TrimStart().StartsWith("{")) return false;
            if (!Regex.IsMatch(json, "\"schemaVersion\"\\s*:") || !Regex.IsMatch(json, "\"algorithmVersion\"\\s*:")) return false;
            if (!Regex.IsMatch(json, "\"deal\"\\s*:\\s*\\{")) return false;
            try
            {
                // Older exports can omit fields. Keep their historical defaults during migration.
                var candidate = new BattlePreset();
                JsonUtility.FromJsonOverwrite(json,candidate);
                if (candidate == null || candidate.schemaVersion != 1 || candidate.algorithmVersion != Algorithm ||
                    (candidate.motionVersion != Version && candidate.motionVersion != "1.0.49" &&
                        candidate.motionVersion != "1.0.48" &&
                        candidate.motionVersion != "1.0.47" &&
                        candidate.motionVersion != "1.0.46" &&
                        candidate.motionVersion != "1.0.45" &&
                        candidate.motionVersion != "1.0.44" &&
                        candidate.motionVersion != "1.0.43" &&
                        candidate.motionVersion != "1.0.42" &&
                        candidate.motionVersion != "1.0.41" &&
                        candidate.motionVersion != "1.0.40" &&
                        candidate.motionVersion != "1.0.39" &&
                        candidate.motionVersion != "1.0.38" &&
                        candidate.motionVersion != "1.0.37" &&
                        candidate.motionVersion != "1.0.36" &&
                        candidate.motionVersion != "1.0.35" &&
                        candidate.motionVersion != "1.0.34" &&
                        candidate.motionVersion != "1.0.33" &&
                        candidate.motionVersion != "1.0.32" &&
                        candidate.motionVersion != "1.0.31" &&
                        candidate.motionVersion != "1.0.30" &&
                        candidate.motionVersion != "1.0.29" &&
                        candidate.motionVersion != "1.0.28" &&
                        candidate.motionVersion != "1.0.27" &&
                        candidate.motionVersion != "1.0.26" &&
                        candidate.motionVersion != "1.0.25" &&
                        candidate.motionVersion != "1.0.24" &&
                        candidate.motionVersion != "1.0.23" &&
                        candidate.motionVersion != "1.0.22" &&
                        candidate.motionVersion != "1.0.21" &&
                        candidate.motionVersion != "1.0.20" &&
                        candidate.motionVersion != "1.0.19" &&
                        candidate.motionVersion != "1.0.18" &&
                        candidate.motionVersion != "1.0.17" &&
                        candidate.motionVersion != "1.0.16" &&
                        candidate.motionVersion != "1.0.15" &&
                        candidate.motionVersion != "1.0.14" && candidate.motionVersion != "1.0.13" &&
                        candidate.motionVersion != "1.0.12" && candidate.motionVersion != "1.0.11" &&
                        candidate.motionVersion != "1.0.10" && candidate.motionVersion != "1.0.9" &&
                        candidate.motionVersion != "1.0.8" &&
                        candidate.motionVersion != "1.0.7" &&
                        candidate.motionVersion != "1.0.6" &&
                        candidate.motionVersion != "1.0.5" && candidate.motionVersion != "1.0.4" &&
                        candidate.motionVersion != "1.0.3" && candidate.motionVersion != "1.0.2" &&
                        candidate.motionVersion != "1.0.1" && candidate.motionVersion != "1.0.0") ||
                    candidate.deal == null || candidate.deal.draw == null ||
                    candidate.deal.flight == null || candidate.deal.land == null || candidate.deal.flip == null ||
                    candidate.deal.sequence == null || candidate.deal.layout == null ||
                    candidate.deal.effects == null || candidate.deal.audio == null) return false;
                if (candidate.motionVersion=="1.0.37" || candidate.motionVersion=="1.0.38")
                {
                    if (Regex.IsMatch(json,"\"statTextDuration\"\\s*:"))
                    {
                        float total = Mathf.Clamp(candidate.statTextDuration,240,820);
                        candidate.statTextHold = Mathf.Round(total*.31f);
                        candidate.statTextDuration = total-candidate.statTextHold;
                    }
                    if (Regex.IsMatch(json,"\"damageTextDuration\"\\s*:"))
                    {
                        float total = Mathf.Clamp(candidate.damageTextDuration,230,760);
                        candidate.damageTextHold = Mathf.Round(total*.20f);
                        candidate.damageTextDuration = total-candidate.damageTextHold;
                    }
                }
                candidate.Normalize();
                preset = candidate;
                issue = null;
                return true;
            }
            catch (Exception error) when (error is ArgumentException || error is NullReferenceException)
            {
                issue = "JSON 无效：" + error.Message;
                return false;
            }
        }

        public string Write()
        {
            Normalize();
            string json = JsonUtility.ToJson(this, true);
            return Regex.Replace(json, @"(?<=:\s)-?\d+\.\d+(?:[eE][+-]?\d+)?", match =>
                float.Parse(match.Value, CultureInfo.InvariantCulture).ToString("0.######", CultureInfo.InvariantCulture));
        }

        public void Normalize()
        {
            motionVersion = Version;
            deal.ClampInPlace();
            foreach (var spec in BattleParameter.All)
                if (spec.Group != 1) spec.Write(this, spec.Read(this));
            deal.sequence.dealGapMs = Mathf.Clamp(deal.sequence.dealGapMs,0,600);
            if (!TryCircleColor(circleColor,out string hex)) hex="#690A0E";
            circleColor=hex;
        }

        public static bool TryCircleColor(string text,out string hex)
        {
            hex=text?.Trim().ToUpperInvariant();
            return hex != null && Regex.IsMatch(hex,@"\A#[0-9A-F]{6}\z");
        }
    }

    public sealed class BattleParameter
    {
        public readonly int Group, Digits;
        public readonly string Name, Hint;
        public readonly float Min, Max, Step;
        readonly Func<BattlePreset, float> read;
        readonly Action<BattlePreset, float> write;

        BattleParameter(int group, string name, string hint, float min, float max, int digits,
            Func<BattlePreset, float> get, Action<BattlePreset, float> set, float step = 0)
        {
            Group = group; Name = name; Hint = hint; Min = min; Max = max; Digits = digits;
            read = get; write = set; Step = step;
        }

        public float Read(BattlePreset preset) => read(preset);
        public void Write(BattlePreset preset, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = read(BattlePreset.CreateFactory());
            float factor = Mathf.Pow(10, Digits);
            value = Mathf.Clamp(value, Min, Max);
            if (Step > 0) value = Mathf.Round(value / Step) * Step;
            write(preset, Mathf.Clamp(Mathf.Round(value * factor) / factor,Min,Max));
        }
        public string Display(BattlePreset preset) => Read(preset).ToString("F" + Digits, CultureInfo.InvariantCulture);

        public static readonly BattleParameter[] All = {
            new BattleParameter(0,"悬停时长 (ms)","纸牌霓虹与按钮悬停过渡",20,300,0, p=>p.hover,(p,v)=>p.hover=v),
            new BattleParameter(0,"按下时长 (ms)","按钮视觉缩到 97% 的时间",15,180,0,p=>p.press,(p,v)=>p.press=v),
            new BattleParameter(0,"回弹时长 (ms)","松开后回到原始比例",30,300,0,p=>p.release,(p,v)=>p.release=v),
            new BattleParameter(0,"换色时长 (ms)","行动方切换时，明牌与主属性图标在彩色和灰阶之间过渡",30,450,0,p=>p.cardColor,(p,v)=>p.cardColor=v),
            new BattleParameter(1,"发牌预备时间 (ms)","牌从牌堆抽离前的短暂蓄势时间。",0,450,0,p=>p.deal.draw.anticipationMs, (p,v)=>p.deal.draw.anticipationMs=v,5),
            new BattleParameter(1,"抽牌抬起距离 (px)","牌离开牌堆时沿视觉纵向抬起的设计像素。",0,90,0,p=>p.deal.draw.liftPx, (p,v)=>p.deal.draw.liftPx=v,1),
            new BattleParameter(1,"飞行时间 (ms)","单张牌从牌堆到目标槽位的飞行时间。",160,1200,0,p=>p.deal.flight.durationMs, (p,v)=>p.deal.flight.durationMs=v,5),
            new BattleParameter(1,"飞行弧高 (px)","牌的抛物线最高点高度，不保存起点和目标坐标。",0,360,0,p=>p.deal.flight.arcPx, (p,v)=>p.deal.flight.arcPx=v,2),
            new BattleParameter(1,"飞行横向偏移 (px)","给轨迹增加受控横向偏移；正负方向由参数决定。",-140,140,0,p=>p.deal.flight.lateralPx, (p,v)=>p.deal.flight.lateralPx=v,1),
            new BattleParameter(1,"起始旋转 (度)","牌离开牌堆时的初始角度。",0,35,1,p=>p.deal.flight.startRotationDeg, (p,v)=>p.deal.flight.startRotationDeg=v,.5f),
            new BattleParameter(1,"飞行旋转量 (度)","整个飞行阶段附加的旋转量。",-90,90,0,p=>p.deal.flight.spinDeg, (p,v)=>p.deal.flight.spinDeg=v,1),
            new BattleParameter(1,"飞行起始缩放 (倍)","牌离开牌堆时相对最终尺寸的比例。",.7f,1.15f,2,p=>p.deal.flight.startScale, (p,v)=>p.deal.flight.startScale=v,.01f),
            new BattleParameter(1,"落地时间 (ms)","飞行结束后压缩、滑移和回弹复位的时间。",70,700,0,p=>p.deal.land.durationMs, (p,v)=>p.deal.land.durationMs=v,5),
            new BattleParameter(1,"落地横向压缩 (倍)","牌接触桌面时的 X 轴比例。",.72f,1.05f,3,p=>p.deal.land.squashX, (p,v)=>p.deal.land.squashX=v,.005f),
            new BattleParameter(1,"落地纵向拉伸 (倍)","牌接触桌面时的 Y 轴比例。",.95f,1.28f,3,p=>p.deal.land.squashY, (p,v)=>p.deal.land.squashY=v,.005f),
            new BattleParameter(1,"落地滑移 (px)","碰桌后沿飞行方向滑向牌位的距离。",0,140,0,p=>p.deal.land.slidePx, (p,v)=>p.deal.land.slidePx=v,1),
            new BattleParameter(1,"接触停顿 (ms)","牌碰到桌面后，开始滑行前停多久。",0,180,0,p=>p.deal.land.impactHoldMs, (p,v)=>p.deal.land.impactHoldMs=v,5),
            new BattleParameter(1,"横向散落 (px)","每张牌目标位置的确定性横向微偏移上限。",0,55,0,p=>p.deal.land.scatterXPx, (p,v)=>p.deal.land.scatterXPx=v,1),
            new BattleParameter(1,"纵向散落 (px)","每张牌目标位置的确定性纵向微偏移上限。",0,35,0,p=>p.deal.land.scatterYPx, (p,v)=>p.deal.land.scatterYPx=v,1),
            new BattleParameter(1,"落地角度随机 (度)","每张牌落地后的确定性角度微差上限。",0,12,1,p=>p.deal.land.rotationJitterDeg, (p,v)=>p.deal.land.rotationJitterDeg=v,.2f),
            new BattleParameter(1,"翻牌时间 (ms)","牌背收窄、切换正面并展开的完整时间。",90,900,0,p=>p.deal.flip.durationMs, (p,v)=>p.deal.flip.durationMs=v,5),
            new BattleParameter(1,"翻牌中点停顿 (ms)","牌最窄处保持的短暂停顿，强化翻面辨识。",0,260,0,p=>p.deal.flip.midpointHoldMs, (p,v)=>p.deal.flip.midpointHoldMs=v,5),
            new BattleParameter(1,"飞行翻牌起点","飞行中开始翻面的进度。数值越小越早翻。",.25f,.82f,2,p=>p.deal.flip.flightStart, (p,v)=>p.deal.flip.flightStart=v,.01f),
            new BattleParameter(1,"连续发牌间隔 (ms)","双牌连发时，前一张结束后到下一张起飞前的等待时间。",0,600,0,p=>p.deal.sequence.dealGapMs, (p,v)=>p.deal.sequence.dealGapMs=v,5),
            new BattleParameter(2,"普通停留 (ms)","浮入后完整停留的时间，之后开始上掠淡出",0,800,0,p=>p.statTextHold,(p,v)=>p.statTextHold=v),
            new BattleParameter(2,"扣血停留 (ms)","炸开后收回原字号，渐隐前的停留时间",0,800,0,p=>p.damageTextHold,(p,v)=>p.damageTextHold=v),
            new BattleParameter(2,"点数落笔 (ms)","直接显示最终点数",40,500,0,p=>p.point,(p,v)=>p.point=v),
            new BattleParameter(2,"金线显现 (ms)","到 21 后，金色笔迹从左向右揭开",50,600,0,p=>p.underline,(p,v)=>p.underline=v),
            new BattleParameter(2,"资源填充 (ms)","生命与气势沿各自斜线方向补入或退回",50,800,0,p=>p.resource,(p,v)=>p.resource=v),
            new BattleParameter(2,"普通动作 (ms)","浮入与上掠淡出的时间之和，停留另计",160,700,0,p=>p.statTextDuration,(p,v)=>p.statTextDuration=v),
            new BattleParameter(2,"上浮距离 (px)","普通增减飘字的向上移动距离",6,47,0,p=>p.statTextRise,(p,v)=>p.statTextRise=v),
            new BattleParameter(2,"扣血动作 (ms)","炸开、收回与原地淡出的时长，停留另计",180,720,0,p=>p.damageTextDuration,(p,v)=>p.damageTextDuration=v),
            new BattleParameter(2,"扣血放大 (倍)","扣血数字炸开时的字号倍率",1.08f,6,2,p=>p.damageTextScale,(p,v)=>p.damageTextScale=v),
            new BattleParameter(3,"开盖时长 (ms)","不开火；仅到打开未燃烧",45,450,0,p=>p.open,(p,v)=>p.open=v),
            new BattleParameter(3,"合盖时长 (ms)","熄灭时不倒放火星",45,450,0,p=>p.close,(p,v)=>p.close=v),
            new BattleParameter(3,"擦火到起苗 (ms)","火口瞬闪持续时间，控制火苗何时出现",25,180,0,p=>p.spark,(p,v)=>p.spark=v),
            new BattleParameter(3,"火星飞散 (ms)","外飞碎片从出现到消退的时间",120,BattlePreset.MaxSparkTimeMs,0,p=>p.sparkFlight,(p,v)=>p.sparkFlight=v),
            new BattleParameter(3,"火星散开 (px)","火星从点火口向外甩出的距离",20,BattlePreset.MaxSparkSpreadPx,0,p=>p.sparkSpread,(p,v)=>p.sparkSpread=v),
            new BattleParameter(3,"火星强度","同时影响火星亮度、笔迹粗细和亮段，0 为隐藏",0,BattlePreset.MaxSparkStrength,2,p=>p.sparkStrength,(p,v)=>p.sparkStrength=v),
            new BattleParameter(3,"火苗起势 (ms)","从灯芯长出并稳定下来",40,450,0,p=>p.flameRise,(p,v)=>p.flameRise=v),
            new BattleParameter(3,"循环速度","设为12时每秒播放24张。设为0时火苗和暖光停在第1张",0,20,0,p=>p.flameFps,(p,v)=>p.flameFps=v),
            new BattleParameter(3,"暖光强度","调整桌面暖光亮度。稳燃时暖光随火苗轻微偏移和明暗变化",0,1,2,p=>p.warm,(p,v)=>p.warm=v),
            new BattleParameter(3,"余光衰减 (ms)","火苗已遮住时缓慢收光",20,400,0,p=>p.warmFall,(p,v)=>p.warmFall=v),
            new BattleParameter(4,"掠影间隔 (s)","两次掠影间的平均静止时间，略有变化",5,30,1,p=>p.shadowInterval,(p,v)=>p.shadowInterval=v),
            new BattleParameter(4,"掠影时长 (ms)","淡影沿本次随机路线掠过的时间",550,2100,0,p=>p.shadowDuration,(p,v)=>p.shadowDuration=v),
            new BattleParameter(4,"掠影深度","柔和遮光的强弱，0 为停用",0,BattlePreset.MaxShadowStrength,2,p=>p.shadowStrength,(p,v)=>p.shadowStrength=v),
            new BattleParameter(4,"冰块间隔 (s)","停稳后等待下一次动作，约 70% 滑动、30% 原地浮动",4,24,1,p=>p.iceInterval,(p,v)=>p.iceInterval=v),
            new BattleParameter(4,"冰块滑动 (ms)","冰块从起滑到抵达停点的时间，约三分之二用于逐渐减速。滑动到点后有 30% 的几率上下浮动",1200,3600,0,p=>p.iceDuration,(p,v)=>p.iceDuration=v),
            new BattleParameter(4,"冰块活动范围 (px)","调整杯内停点的分布范围，0 为停用",0,9,1,p=>p.iceTravel,(p,v)=>p.iceTravel=v),
            new BattleParameter(5,"画线时长 (ms)","重发图标红圈的完整落笔时长",260,1600,0,p=>p.circleDuration,(p,v)=>p.circleDuration=v),
            new BattleParameter(5,"画线粗细 (px)","调整红圈主笔画的粗细",1,12,1,p=>p.circleWidth,(p,v)=>p.circleWidth=v),
            new BattleParameter(5,"画线柔边 (px)","线条两侧的透明羽化范围",.5f,3,2,p=>p.circleFeather,(p,v)=>p.circleFeather=v),
            new BattleParameter(5,"收尖长度 (px)","圆圈起笔和收笔的收尖长度",4,34,0,p=>p.circleTaper,(p,v)=>p.circleTaper=v),
            new BattleParameter(5,"横向留白 (px)","圆圈左右超出图标的留白",0,60,0,p=>p.circlePadX,(p,v)=>p.circlePadX=v),
            new BattleParameter(5,"纵向留白 (px)","圆圈上下超出图标的留白",0,40,0,p=>p.circlePadY,(p,v)=>p.circlePadY=v)
        };
    }
}
