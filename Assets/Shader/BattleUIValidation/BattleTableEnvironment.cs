using UnityEngine;

namespace Miscalculation.BattleUI.Validation
{
    public sealed partial class BattleTable
    {
        readonly System.Random ambientTiming = new System.Random(14193);
        readonly System.Random shadowShapes = new System.Random(7031);
        readonly System.Random shadowRoutes = new System.Random(11857);
        readonly System.Random iceRoutes = new System.Random(46391);
        readonly System.Random iceEvents = new System.Random(35201);
        readonly System.Random iceArrivalFloats = new System.Random(62317);
        readonly int[] shadowOrder = { 0, 1, 2 };
        // XY are fractions of the travel setting, Z is the settled angle at default travel.
        static readonly Vector3[] IceStops = {
            new Vector3(-.77f,.16f,-2.1f), new Vector3(-.44f,-.54f,1.7f),
            new Vector3(-.04f,.68f,-1.1f), new Vector3(.75f,.38f,2.1f),
            new Vector3(.64f,-.49f,-1.6f)
        };
        // The two arrows and the original upper placement in 1920×1080 design pixels.
        static readonly Vector2 LongShadowEntry = new Vector2(167,778);
        static readonly Vector2 ShortShadowEntry = new Vector2(12,416);
        static readonly Vector2 ShadowExit = new Vector2(187,69);
        static readonly Vector2 ShadowRest = new Vector2(183,63);
        internal const float IcePeakSpeedFraction=.33f;
        internal const float IceFirstFloatSeconds=.64f, IceSecondFloatSeconds=.49f;
        internal const float IceFloatSeconds=IceFirstFloatSeconds+IceSecondFloatSeconds;
        const double IceFloatInPlaceChance=.30, IceFloatAfterSlideChance=.30;
        enum IceMotion { Waiting, Sliding, Floating }
        [SerializeField] TableEdgeShadow tabletopShadow;
        [SerializeField] RectTransform glass, ice;
        Vector2 shadowOrigin;
        float iceRestAngle;
        Vector2 iceOrigin, iceFrom, iceTo;
        float shadowAge=-5, iceAge=-2.8f;
        float iceFromAngle, iceToAngle, iceMoveDuration, iceArcHeight, iceFloatHeight;
        int iceStop=-1;
        int nextShadow=TableEdgeShadow.ShapeCount;
        internal int ShadowVariant { get; private set; } = -1;
        internal Vector2 ShadowEntry { get; private set; }
        bool ambientFrozen;
        IceMotion iceMotion;

        internal void FreezeAmbient(bool value)
        {
            ambientFrozen=value;
            if (!value) return;
            tabletopShadow.enabled=false;
            ice.anchoredPosition=iceOrigin;
            ice.localRotation=Quaternion.Euler(0,0,iceRestAngle);
            iceMotion=IceMotion.Waiting;
            iceStop=-1;
            shadowAge=-5;
            iceAge=-2.8f;
        }

        internal void PreviewTableShadow()
        {
            ambientFrozen=false;
            shadowAge=0;
            SelectShadowPass();
        }

        internal void PreviewGlassIce()
        {
            ambientFrozen=false;
            if (Preset.iceTravel>0 && !IceMoving) BeginIceEvent();
        }

        internal bool ShadowVisible => tabletopShadow.enabled;
        internal float ShadowOpacity => tabletopShadow.enabled?tabletopShadow.canvasRenderer.GetAlpha():0;
        internal Vector2 ShadowPosition => tabletopShadow.rectTransform.anchoredPosition;
        internal bool IceMoving => iceMotion!=IceMotion.Waiting;
        internal bool IceSliding => iceMotion==IceMotion.Sliding;
        internal bool IceFloating => iceMotion==IceMotion.Floating;
        internal Vector2 IceOffset => ice.anchoredPosition-iceOrigin;
        internal float IceAngle => Mathf.DeltaAngle(0,ice.localEulerAngles.z);
        internal Vector2 IceCenterOnTable
        {
            get
            {
                Vector2 position=glass.anchoredPosition+
                    new Vector2(-glass.sizeDelta.x*.5f,glass.sizeDelta.y*.5f)+ice.anchoredPosition;
                return new Vector2(position.x,-position.y);
            }
        }
        internal static int IceStopCount => IceStops.Length;
        internal int IceStop => iceStop;
        internal RectTransform Glass => glass;

        internal void AdvanceAmbient(float dt)
        {
            if (ambientFrozen) return;
            bool shadowWaiting=shadowAge<0;
            shadowAge+=dt;
            if (shadowWaiting && shadowAge>=0) SelectShadowPass();
            AnimateShadow();
            AnimateIce(dt);
        }

        void AnimateShadow()
        {
            float duration=Preset.shadowDuration*.001f;
            if (shadowAge>=duration) shadowAge=-Wait(Preset.shadowInterval);
            bool visible=shadowAge>0 && Preset.shadowStrength>0;
            if (tabletopShadow.enabled!=visible) tabletopShadow.enabled=visible;
            if (!visible) return;
            float phase=shadowAge/duration;
            tabletopShadow.rectTransform.anchoredPosition=shadowOrigin+ShadowPositionAt(ShadowEntry,phase);
            float fade=Mathf.Min(Mathf.InverseLerp(0,.18f,phase),1-Mathf.InverseLerp(.84f,1,phase));
            tabletopShadow.canvasRenderer.SetAlpha(Preset.shadowStrength*.27f*Mathf.SmoothStep(0,1,fade));
        }

        internal static Vector2 SampleShadowEntry(System.Random routes) =>
            Vector2.Lerp(LongShadowEntry,ShortShadowEntry,(float)routes.NextDouble());

        internal static Vector2 ShadowPositionAt(Vector2 entry,float phase)
        {
            Vector2 offset=Vector2.Lerp(entry,ShadowExit,phase)-ShadowRest;
            return new Vector2(offset.x,-offset.y);
        }

        void SelectShadowPass()
        {
            // Select once per crossing, and keep the projection stable while moving.
            ShadowEntry=SampleShadowEntry(shadowRoutes);
            if (nextShadow==shadowOrder.Length)
            {
                for (int index=shadowOrder.Length-1; index>0; --index)
                {
                    int swap=shadowShapes.Next(index+1);
                    (shadowOrder[index],shadowOrder[swap])=(shadowOrder[swap],shadowOrder[index]);
                }
                if (shadowOrder[0]==ShadowVariant)
                    (shadowOrder[0],shadowOrder[1])=(shadowOrder[1],shadowOrder[0]);
                nextShadow=0;
            }
            ShadowVariant=shadowOrder[nextShadow++];
            float width=.96f+.08f*(float)shadowShapes.NextDouble();
            float height=.97f+.06f*(float)shadowShapes.NextDouble();
            float lean=-.014f+.028f*(float)shadowShapes.NextDouble();
            tabletopShadow.SetShape(ShadowVariant,width,height,lean);
        }

        internal static int PickIceStop(System.Random random,int previous)
        {
            int choice=random.Next(previous<0?IceStops.Length:IceStops.Length-1);
            return previous>=0 && choice>=previous?choice+1:choice;
        }

        void BeginIceEvent()
        {
            iceAge=0;
            float travel=Preset.iceTravel;
            iceFloatHeight=.72f*Mathf.Min(1,travel/7);
            if (iceEvents.NextDouble()<IceFloatInPlaceChance)
            {
                iceTo=ice.anchoredPosition;
                iceMotion=IceMotion.Floating;
                return;
            }

            iceStop=PickIceStop(iceRoutes,iceStop);
            Vector3 stop=IceStops[iceStop];
            iceFrom=ice.anchoredPosition;
            iceFromAngle=IceAngle;
            iceTo=iceOrigin+travel*new Vector2(stop.x,stop.y);
            iceToAngle=iceRestAngle+stop.z*travel/7;
            iceArcHeight=Mathf.Min(.65f,Vector2.Distance(iceTo,iceFrom)*.10f);
            iceMoveDuration=Preset.iceDuration*.001f;
            iceMotion=IceMotion.Sliding;
        }

        void AnimateIce(float dt)
        {
            iceAge+=dt;
            if (!IceMoving && iceAge<0) return;
            if (Preset.iceTravel<=0)
            {
                if (IceFloating) ice.anchoredPosition=iceTo;
                WaitForIceEvent();
                return;
            }
            if (!IceMoving)
            {
                float elapsed=iceAge;
                BeginIceEvent();
                iceAge=elapsed;
            }
            if (IceSliding)
            {
                if (iceAge<iceMoveDuration)
                {
                    float progress=IceSlideProgress(iceAge/iceMoveDuration);
                    float bend=iceArcHeight*4*progress*(1-progress);
                    ice.anchoredPosition=Vector2.Lerp(iceFrom,iceTo,progress)+new Vector2(0,bend);
                    ice.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(iceFromAngle,iceToAngle,progress));
                    return;
                }
                ice.anchoredPosition=iceTo;
                ice.localRotation=Quaternion.Euler(0,0,iceToAngle);
                if (iceArrivalFloats.NextDouble()>=IceFloatAfterSlideChance)
                {
                    WaitForIceEvent();
                    return;
                }
                iceMotion=IceMotion.Floating;
                iceAge-=iceMoveDuration;
            }
            if (iceAge>=IceFloatSeconds)
            {
                ice.anchoredPosition=iceTo;
                WaitForIceEvent();
                return;
            }
            float height=iceAge<IceFirstFloatSeconds
                ? iceFloatHeight*IceFloatPulse(iceAge/IceFirstFloatSeconds)
                : iceFloatHeight/3*IceFloatPulse((iceAge-IceFirstFloatSeconds)/IceSecondFloatSeconds);
            ice.anchoredPosition=iceTo+Vector2.up*height;
        }

        void WaitForIceEvent()
        {
            iceMotion=IceMotion.Waiting;
            iceAge=-Wait(Preset.iceInterval);
        }

        // Each lift begins and ends at the waterline with zero vertical speed.
        static float IceFloatPulse(float t)
        {
            float lift=4*t*(1-t);
            return lift*lift;
        }

        static float IceSlideProgress(float phase)
        {
            // Integrate a smooth velocity ramp with a longer braking phase.
            // Both segments meet at the same speed and settle with zero acceleration.
            if (phase<IcePeakSpeedFraction)
            {
                float t=phase/IcePeakSpeedFraction;
                return IcePeakSpeedFraction*t*t*t*(2-t);
            }
            float braking=1-IcePeakSpeedFraction;
            float remaining=(1-phase)/braking;
            return 1-braking*remaining*remaining*remaining*(2-remaining);
        }

        float Wait(float seconds) => seconds*(.8f+.4f*(float)ambientTiming.NextDouble());
    }
}
