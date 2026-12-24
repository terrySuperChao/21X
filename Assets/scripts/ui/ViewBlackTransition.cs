using System;
using Miscalculation.Motion.Common;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 整页过渡。页面显示时调用 PlayEntrance，离开时把原切页回调交给 PlayExit。
/// 与具体页面、存档和环境控制器无关，子弹窗无需挂载。
/// </summary>
[DisallowMultipleComponent]
public sealed class ViewBlackTransition : MonoBehaviour
{
    public TextAsset commonJson;
    public FullScreenBlackTransition screenFade;
    public bool Transitioning { get; private set; }

    Action afterExit;
    bool configured;

    void Awake()
    {
        if (!screenFade || !screenFade.blackOverlay)
        {
            Debug.LogError("整页黑场缺少过渡组件或遮罩", this);
            return;
        }

        ResetCover();
        try
        {
            var common = MotionProfileIO.ReadPreset(commonJson);
            screenFade.Configure(common.screen, common.reducedMotion);
            configured = true;
        }
        catch (ArgumentException e)
        {
            Debug.LogError("整页黑场配置无效，保留直接切页。" + e.Message, this);
        }
    }

    public void PlayEntrance()
    {
        if (!configured || !isActiveAndEnabled || Transitioning) return;
        Begin();
        screenFade.PlayEntrance();
        screenFade.blackOverlay.raycastTarget = true;
    }

    public void PlayExit(Action next)
    {
        if (Transitioning || next == null) return;
        if (!configured || !isActiveAndEnabled)
        {
            next();
            return;
        }

        afterExit = next;
        Begin();
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        screenFade.PlayExit();
    }

    void Begin()
    {
        Transitioning = true;
        screenFade.Completed += Complete;
    }

    void Complete()
    {
        screenFade.Completed -= Complete;
        var next = afterExit;
        afterExit = null;
        Transitioning = false;
        next?.Invoke();
    }

    void ResetCover()
    {
        screenFade.SetImmediate(false);
        screenFade.blackOverlay.raycastTarget = false;
    }

    void OnDisable()
    {
        if (screenFade)
        {
            screenFade.Completed -= Complete;
            if (screenFade.blackOverlay) ResetCover();
        }
        afterExit = null;
        Transitioning = false;
    }
}
