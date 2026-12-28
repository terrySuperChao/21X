using Miscalculation.CharacterLobby;
using Miscalculation.HallMotion;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>沿「开始游戏」的排字方向短暂分开青紫套印。按钮和筹码保持原位。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Button), typeof(HoverImage))]
public sealed class LobbyStartPrompt : MonoBehaviour
{
    [Header("沿用主菜单的偶发提示与减少动态设置")]
    [SerializeField] MenuInteractionSettings timing;
    [SerializeField] HallMotionSettings motion;
    [SerializeField] LobbyController lobby;
    [Header("开始游戏文字及原有两层投影")]
    [SerializeField] Text label;
    [SerializeField] Shadow magenta;
    [SerializeField] Shadow cyan;

    Button button;
    HoverImage hover;
    System.Random random;
    Vector2 origin, purpleOffset, cyanOffset;
    float nextPrompt;
    bool playing;

    void Awake()
    {
        button = GetComponent<Button>();
        hover = GetComponent<HoverImage>();
        // 独立于发牌、关卡及环境随机序列。
        random = new System.Random(unchecked(System.Environment.TickCount * 397) ^ GetInstanceID());
    }

    void OnEnable()
    {
        if (!timing || !motion || !lobby || !label || !magenta || !cyan)
        {
            Debug.LogError("大厅开始提示缺少文字、投影或动效配置", this);
            enabled = false;
            return;
        }
        Schedule();
    }

    void Schedule()
    {
        nextPrompt = Time.unscaledTime + Mathf.Lerp(timing.highlightPromptMinSeconds,
            timing.highlightPromptMaxSeconds, (float)random.NextDouble());
    }

    void LateUpdate()
    {
        float elapsed = Time.unscaledTime - nextPrompt;
        if (elapsed < 0f) return;
        float duration = timing.highlightPromptDurationSeconds;
        if (elapsed >= duration || motion.reducedMotion || lobby.Transitioning ||
            hover.IsHovering || !button.isActiveAndEnabled || !button.IsInteractable() ||
            (EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject) ||
            UIMgr.Instance.HasAlert)
        {
            Restore();
            Schedule();
            return;
        }

        if (!playing)
        {
            origin = label.rectTransform.anchoredPosition;
            purpleOffset = magenta.effectDistance;
            cyanOffset = cyan.effectDistance;
            playing = true;
        }
        // 主菜单的青影在左，大厅在右。白字反向轻移 1 px，影子按文字局部 X 轴分离。
        float pulse = Mathf.Sin(Mathf.PI * elapsed / duration);
        float shift = timing.highlightPromptOffset * pulse;
        Vector2 axis = label.rectTransform.localRotation * Vector3.right;
        label.rectTransform.anchoredPosition = origin - axis * pulse;
        magenta.effectDistance = purpleOffset - Vector2.right * shift;
        // uGUI 后一层 Shadow 同时复制正文和前一层影子，补回前一层向左收掉的宽度。
        float compensation = Mathf.Max(0, purpleOffset.x) - Mathf.Max(0, purpleOffset.x - shift);
        cyan.effectDistance = cyanOffset + Vector2.right * (shift + compensation);
    }

    void OnDisable() => Restore();

    void Restore()
    {
        if (!playing) return;
        playing = false;
        if (label) label.rectTransform.anchoredPosition = origin;
        if (magenta) magenta.effectDistance = purpleOffset;
        if (cyan) cyan.effectDistance = cyanOffset;
    }
}
