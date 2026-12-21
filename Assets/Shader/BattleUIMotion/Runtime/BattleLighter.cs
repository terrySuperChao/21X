using System;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI
{
    public enum LighterState { Closed, Opening, Open, Striking, Burning, Closing }
    public enum LighterCue { Open, Close, Strike, Ignite }

    public sealed class BattleLighter : MonoBehaviour
    {
        public Image shell, emission, glow, naturalEmission;
        public Button body, burner, wheel, lid, flameHit;
        public Sprite closed, open, intermediateA, intermediateB, sparks;
        public Sprite[] hingeFrames, naturalFlame, naturalIgnition;
        public LighterSparks sparkBurst;
        // Each entry describes the signed light offset and relative intensity of one baked flame frame.
        public Vector2[] naturalFlameLightPose;
        public BattlePreset Preset { get; set; } = BattlePreset.CreateFactory();
        public LighterState State { get; private set; }
        public event Action<LighterCue> Cue;
        float age, warmTime, flamePhase, lightAtExtinguish;
        Vector2 lightOrigin;
        bool didExtinguish, closeFromFire;
        Sprite current;

        void OnEnable()
        {
            if (body) body.onClick.AddListener(ClickBody);
            if (burner) burner.onClick.AddListener(ClickBurner);
            if (wheel) wheel.onClick.AddListener(ClickBurner);
            if (lid) lid.onClick.AddListener(ClickBody);
            if (flameHit) flameHit.onClick.AddListener(ClickBody);
            if (glow) lightOrigin=glow.rectTransform.anchoredPosition;
            ResetProp();
        }

        void OnDisable()
        {
            if (body) body.onClick.RemoveListener(ClickBody);
            if (burner) burner.onClick.RemoveListener(ClickBurner);
            if (wheel) wheel.onClick.RemoveListener(ClickBurner);
            if (lid) lid.onClick.RemoveListener(ClickBody);
            if (flameHit) flameHit.onClick.RemoveListener(ClickBody);
            ResetProp();
        }

        public void ResetProp()
        {
            State = LighterState.Closed;
            age = warmTime = 0;
            flamePhase = lightAtExtinguish = 0;
            closeFromFire = didExtinguish = false;
            ShowShell(closed);
            SetEmission(null);
            if (sparkBurst) sparkBurst.Clear();
            if (glow) glow.rectTransform.anchoredPosition=lightOrigin;
            SetLight(0);
            SyncHitTargets();
        }

        public void ClickBody()
        {
            if (State == LighterState.Closed) Enter(LighterState.Opening);
            else if (State == LighterState.Open || State == LighterState.Burning) Close();
        }

        public void ClickBurner()
        {
            if (State == LighterState.Open)
            {
                Enter(LighterState.Striking);
                SetEmission(sparks);
                if (sparkBurst) sparkBurst.Play(Preset.sparkFlight*.001f,Preset.sparkSpread,Preset.sparkStrength);
                Cue?.Invoke(LighterCue.Strike);
            }
            else ClickBody();
        }

        void Close()
        {
            closeFromFire = State == LighterState.Burning;
            didExtinguish = !closeFromFire;
            if (sparkBurst) sparkBurst.Clear();
            Enter(LighterState.Closing);
        }

        void Enter(LighterState state)
        {
            State = state;
            age = 0;
            SyncHitTargets();
        }

        void SyncHitTargets()
        {
            bool openOrBurning = State == LighterState.Open || State == LighterState.Burning;
            if (burner) burner.gameObject.SetActive(openOrBurning);
            if (wheel) wheel.gameObject.SetActive(openOrBurning);
            if (lid) lid.gameObject.SetActive(State == LighterState.Open || State == LighterState.Burning);
            if (flameHit) flameHit.gameObject.SetActive(State == LighterState.Burning);
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        public void Advance(float delta)
        {
            if (delta <= 0 || float.IsNaN(delta) || float.IsInfinity(delta)) return;
            if (sparkBurst) sparkBurst.Advance(delta);
            age += delta;
            if (State == LighterState.Opening)
            {
                ShowShell(Hinge(age * 1000 / Preset.open));
                if (age * 1000 >= Preset.open)
                {
                    Enter(LighterState.Open);
                    Cue?.Invoke(LighterCue.Open);
                }
            }
            else if (State == LighterState.Striking)
            {
                if (age * 1000 >= Preset.spark)
                {
                    Enter(LighterState.Burning);
                    warmTime=0;
                    flamePhase=0;
                    RenderFlame(0);
                    Cue?.Invoke(LighterCue.Ignite);
                }
                else SetEmissionAlpha(1-Mathf.SmoothStep(0,1,age*1000/Preset.spark));
            }
            else if (State == LighterState.Burning)
            {
                float rise = Mathf.Clamp01(age * 1000 / Preset.flameRise);
                if (naturalFlame != null && naturalFlame.Length > 0)
                {
                    float fps = Preset.flameFps * 2;
                    float loopDelta = Mathf.Clamp(age - Preset.flameRise * .001f, 0, delta);
                    flamePhase = fps > 0 ? Mathf.Repeat(flamePhase + loopDelta * fps / naturalFlame.Length, 1) : 0;
                }
                RenderFlame(rise);
                RenderWarmLight(rise);
            }
            else if (State == LighterState.Closing)
            {
                float progress = Mathf.Clamp01(age * 1000 / Preset.close);
                ShowShell(Hinge(1 - progress));
                if (closeFromFire && !didExtinguish)
                {
                    if (progress < .36f)
                    {
                        float scale=Mathf.Lerp(1,.35f,progress/.36f);
                        if (naturalEmission && naturalEmission.enabled)
                            naturalEmission.rectTransform.localScale=new Vector3(1,scale,1);
                    }
                    else
                    {
                        SetEmission(null);
                        didExtinguish = true;
                        lightAtExtinguish = glow ? glow.color.a : 0;
                        warmTime = Preset.warmFall * .001f;
                    }
                }
                if (progress >= 1)
                {
                    Cue?.Invoke(LighterCue.Close);
                    Enter(LighterState.Closed);
                }
            }

            if (warmTime > 0)
            {
                warmTime = Mathf.Max(0, warmTime - delta);
                SetLight(lightAtExtinguish * (warmTime * 1000 / Preset.warmFall));
            }
        }

        Sprite Hinge(float openness)
        {
            if (hingeFrames != null && hingeFrames.Length > 1)
            {
                int frame = Mathf.RoundToInt(Mathf.Clamp01(openness)*(hingeFrames.Length-1));
                if (hingeFrames[frame]) return hingeFrames[frame];
            }
            if (openness >= .81f) return open;
            if (openness >= .54f) return intermediateB ? intermediateB : open;
            if (openness >= .23f) return intermediateA ? intermediateA : closed;
            return closed;
        }

        void ShowShell(Sprite next)
        {
            if (shell && current != next) shell.sprite = next;
            current = next;
        }

        void RenderFlame(float rise)
        {
            if (emission && emission.enabled) ShowEmission(emission, null);
            // The painted frames share a wick pivot and play at their original size.
            if (rise < 1 && naturalIgnition != null && naturalIgnition.Length > 0)
            {
                int index = Mathf.Min((int)(rise * naturalIgnition.Length), naturalIgnition.Length - 1);
                ShowEmission(naturalEmission, naturalIgnition[index]);
            }
            else if (naturalFlame != null && naturalFlame.Length > 0)
                ShowEmission(naturalEmission, naturalFlame[(int)(flamePhase * naturalFlame.Length) % naturalFlame.Length]);
        }

        void RenderWarmLight(float rise)
        {
            if (!glow) return;
            Vector2 pose = Vector2.zero;
            var light = naturalFlameLightPose;
            if (naturalFlame != null && light != null && light.Length > 0 && light.Length == naturalFlame.Length)
            {
                float framePosition = flamePhase * light.Length;
                int frame = (int)framePosition % light.Length;
                pose = Vector2.Lerp(light[frame], light[(frame + 1) % light.Length], framePosition - Mathf.Floor(framePosition));
            }
            // Move the existing glow a few pixels with the lit part of the flame. Keep its size fixed.
            Vector2 position = lightOrigin + new Vector2(pose.x, pose.y * 12) * rise;
            if (glow.rectTransform.anchoredPosition != position)
                glow.rectTransform.anchoredPosition = position;
            SetLight(Preset.warm * rise * (.94f + pose.y * .12f));
        }

        void SetEmissionAlpha(float opacity) => SetEmissionAlpha(emission,opacity);

        static void SetEmissionAlpha(Image target,float opacity)
        {
            if (!target || target.color.a==opacity) return;
            Color color=target.color;
            color.a=opacity;
            target.color=color;
        }

        void SetEmission(Sprite next)
        {
            ShowEmission(naturalEmission,null);
            ShowEmission(emission,next);
        }

        static void ShowEmission(Image target,Sprite next)
        {
            if (!target) return;
            if (target.sprite!=next)
            {
                target.sprite=next;
                target.rectTransform.localScale=Vector3.one;
            }
            SetEmissionAlpha(target,1);
            target.enabled=next;
        }

        void SetLight(float alpha)
        {
            if (!glow) return;
            glow.enabled = alpha > .001f;
            Color color = glow.color;
            color.a = Mathf.Clamp01(alpha);
            if (glow.color != color) glow.color = color;
        }
    }
}
