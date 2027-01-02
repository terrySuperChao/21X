using Miscalculation.CharacterLobby;
using Miscalculation.Motion.LevelSelect;
using UnityEngine;

// 只驱动关卡手牌的表现。牌心命中、配对请求和存档由 BarrierView 决定。
public sealed class BarrierHandMotion : MonoBehaviour
{
    enum Phase { Idle, Drag, Snap, Return }
    Phase phase;
    RectTransform root, face;
    BarrierPoker card;
    LobbyController table;
    LevelSelectMotionProfile settings;
    LevelCardDropTarget target;
    Vector2 home, start, end;
    float homeAngle, startAngle, endAngle, startScale, elapsed, previousX, lastMove;
    bool attached, held;
    BarrierPoker partner;
    internal BarrierPoker Card => card;

    bool Reduced => table.Current.reducedMotion || table.Common == null || table.Common.reducedMotion;

    public void Bind(BarrierPoker poker, LobbyController controller, LevelSelectMotionProfile profile)
    {
        card = poker;
        table = controller;
        settings = profile;
        root = card.card.motionRoot;
        face = card.interactionVisual;
        enabled = false;
    }

    // 只在自由静止时捕获本次发牌的真实落位。快速重抓、改配、撤回都沿用它。
    void RememberHome()
    {
        if (attached || phase != Phase.Idle) return;
        home = root.anchoredPosition;
        homeAngle = Mathf.DeltaAngle(0, root.localEulerAngles.z);
    }

    public void Press()
    {
        RememberHome();
        held = true;
        phase = Phase.Idle;
        previousX = root.anchoredPosition.x;
        lastMove = Time.unscaledTime;
        root.SetAsLastSibling();
        card.setSelected(true);
    }

    public void Drag()
    {
        if (phase != Phase.Drag)
        {
            CancelPulse();
            // 只在真正拖起时解除配对表现。按下后直接松手仍能播放单击撤回。
            attached = false;
            card.Ink.SetImmediate(false);
            phase = Phase.Drag;
            root.localRotation = Quaternion.identity;
            face.localScale = Vector3.one * (Reduced ? 1f : settings.dragScale);
            enabled = true;
        }
        float now = Time.unscaledTime;
        float dt = Mathf.Max(1f / 240f, now - lastMove);
        float x = root.anchoredPosition.x;
        float speed = (x - previousX) / dt;
        float angle = Reduced ? 0f : -Mathf.Clamp(speed / settings.dragTiltFullSpeedPxPerSec, -1f, 1f) * settings.dragTiltMaxDeg;
        Tilt(angle, 16f, dt);
        lastMove = now;
        previousX = x;
    }

    void Tilt(float angle, float rate, float dt)
    {
        float z = Mathf.LerpAngle(face.localEulerAngles.z, angle, 1f - Mathf.Exp(-rate * dt));
        face.localRotation = Quaternion.Euler(0f, 0f, z);
    }

    public void Attach(BarrierPoker npc, bool instant)
    {
        if (instant) RememberHome();
        CancelPulse();
        partner = npc;
        target = npc.GetComponent<LevelCardDropTarget>();
        attached = true;
        // 以公共牌的实际中心为起点，在桌面坐标系排列，不叠加公共牌的随机角度。
        Vector2 center = root.parent.InverseTransformPoint(target.transform.position);
        card.setSelected(false);
        card.Ink.SetCorners(true);
        partner.Ink.SetCorners(true);
        Move(Phase.Snap, center + new Vector2(24f, -14f), 0f, instant);
    }

    public void Return()
    {
        card.setSelected(false);
        // 原位轻点不能打断刚才撤回的碎片重建，也不应启动回位弧线。
        if (!attached && held && phase == Phase.Idle && root.anchoredPosition == home)
        {
            held = false;
            return;
        }
        CancelPulse();
        attached = false;
        card.Ink.Rebuild(false);
        Move(Phase.Return, home, homeAngle, false);
    }

    void CancelPulse()
    {
        if (target) target.ResetFeedbackImmediate();
        target = null;
        partner = null;
    }

    void Move(Phase next, Vector2 position, float rotation, bool instant)
    {
        held = false;
        start = root.anchoredPosition;
        startAngle = root.localEulerAngles.z + face.localEulerAngles.z;
        startScale = face.localScale.x;
        end = position;
        endAngle = rotation;
        phase = next;
        elapsed = 0f;
        if (instant || Reduced)
        {
            Settle(false);
            return;
        }
        enabled = true;
    }

    void Update()
    {
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0, .05f);
        if (phase == Phase.Drag)
        {
            if (Time.unscaledTime - lastMove >= .06f) Tilt(0f, 12f, dt);
            return;
        }
        if (phase == Phase.Idle)
        {
            enabled = false;
            return;
        }

        bool returning = phase == Phase.Return;
        float duration = returning ? settings.returnDurationMs : settings.snapDurationMs;
        elapsed += dt;
        float t = Mathf.Clamp01(elapsed * 1000f / duration);
        if (t >= 1f || Reduced)
        {
            Settle(!Reduced);
            return;
        }
        float e = 1f - Mathf.Pow(1f - t, 3f);
        Vector2 pos = Vector2.Lerp(start, end, e);
        if (returning) pos.y += Mathf.Sin(t * Mathf.PI) * settings.returnArcPx;
        root.anchoredPosition = pos;
        float delta = LevelCardDraggable.InterpolateReleaseTilt(startAngle - endAngle, e);
        face.localRotation = Quaternion.Euler(0f, 0f, endAngle + delta - root.localEulerAngles.z);
        face.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, e);
    }

    void Settle(bool animate)
    {
        root.anchoredPosition = end;
        root.localRotation = Quaternion.Euler(0f, 0f, endAngle);
        face.localScale = Vector3.one;
        face.localRotation = Quaternion.identity;
        phase = Phase.Idle;
        if (attached && target && partner)
        {
            if (animate)
            {
                target.PlayConfirmPulse(face, settings.validPulseScale, settings.validPulseDurationMs);
                card.Ink.Rebuild(true);
                partner.Ink.Rebuild(true);
            }
            else
            {
                card.Ink.SetImmediate(true);
                partner.Ink.SetImmediate(true);
            }
        }
        else if (!animate) card.Ink.SetImmediate(false);
        enabled = false;
    }

    public void ResetForDeal()
    {
        CancelPulse();
        held = false;
        phase = Phase.Idle;
        attached = false;
        face.localRotation = Quaternion.identity;
        face.localScale = Vector3.one;
        card.Ink.SetImmediate(false);
        enabled = false;
    }

    // 页面在拖动或重建期间隐藏时，收回表现层，不能留下半张牌或悬停缩放。
    public void SettleForHide()
    {
        if (!root || !face) return;
        if (!attached && (held || phase == Phase.Return || phase == Phase.Drag))
        {
            end = home;
            endAngle = homeAngle;
        }
        if (phase != Phase.Idle || held) Settle(false);
        held = false;
        CancelPulse();
        card.setSelected(false);
        card.Ink.SetImmediate(attached);
    }

    void OnDestroy()
    {
        if (target) target.ResetFeedbackImmediate();
    }
}
