using System;
using System.Collections;
using System.Collections.Generic;
using Miscalculation.HallMotion;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class EntryView : MonoBehaviour,IBaseView
{
    public GameObject version;
    public GameObject continueGame;
    [SerializeField] private MenuScribbleHover newGameMotion;
    [SerializeField] private ViewBlackTransition transition;
    private readonly List<MenuScribbleHover> pausedMotions = new List<MenuScribbleHover>();
    private bool InputLocked => !isActiveAndEnabled || pausedMotions.Count > 0 || (transition && transition.Transitioning);

    public void init()
    {
        
    }

    public void beforeShow()
    {
        
    }

    public void refresh()
    {
        
    }

    public void afterShow()
    {
        // 保留原来的续局条件。高亮只跟随可见入口，不设置默认焦点。
        bool showContinue = GameDataMgr.Instance.getGameState() != GameState.idle
            || GameDataMgr.Instance.getPageIndex() != PageIndex.EntryView;
        continueGame.SetActive(showContinue);
        newGameMotion.SetHighlighted(!showContinue);
        version.GetComponent<Text>().text = GameVersion.version;
        if (transition) transition.PlayEntrance();
    }

    public void onNewGameClick() {
        if (InputLocked) return;
        LeaveFor(nameof(PageIndex.LobbyView));
    }

    public void onContinueClick() {
        if (InputLocked) return;
        GameDataMgr.Instance.setGameState(GameState.playing);
        GamePropertyMgr.Instance.save();

        string pageName = Enum.GetName(typeof(PageIndex), GameDataMgr.Instance.getPageIndex());
        LeaveFor(pageName);
    }

    private void LeaveFor(string pageName)
    {
        if (!transition || string.IsNullOrEmpty(pageName) || pageName == nameof(EntryView))
        {
            UIMgr.Instance.showView(pageName);
            return;
        }

        PauseMenu();
        transition.PlayExit(() => UIMgr.Instance.showView(pageName));
        StartCoroutine(RecoverIfStillOpen());
    }

    private void PauseMenu()
    {
        // 收笔完成后，同一帧内清除悬停。整页跳转和退出游戏共用。
        // 不改变 Button 状态，也不打断符文和图鉴的置灰显示。
        GetComponentsInChildren(false, pausedMotions);
        pausedMotions.RemoveAll(motion => !motion.enabled || !motion.GetComponent<Button>().interactable);
        foreach (var motion in pausedMotions) motion.enabled = false;
    }

    private IEnumerator RecoverIfStillOpen()
    {
        while (transition && transition.Transitioning) yield return null;
        // 成功切页时旧菜单在帧末销毁。仍存活说明切页失败或过渡被取消。
        yield return null;
        if (transition) transition.PlayEntrance();
        ResumeMenu();
    }

    private void OnEnable()
    {
        if (!transition || !transition.Transitioning) ResumeMenu();
    }

    private void ResumeMenu()
    {
        foreach (var motion in pausedMotions)
            if (motion) motion.enabled = true;
        pausedMotions.Clear();
    }

    public void onRuneClick() {

    }

    public void onGalleryClick() {

    }

    public void onHelpClick()
    {

    }

    public void onSettingClick() {
        if (InputLocked) return;
        // 弹层保留主菜单，清除底层焦点以免回车再次提交。
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        UIMgr.Instance.showView("SettingView");
    }

    public void onQuitClick()
    {
        if (InputLocked) return;
        PauseMenu();
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
        if (isActiveAndEnabled) StartCoroutine(ResumeIfQuitCancelled());
#endif
    }

    private IEnumerator ResumeIfQuitCancelled()
    {
        // 正常退出在帧末结束。若外部监听否决退出，下一轮仍可操作，不重播入场。
        yield return null;
        yield return null;
        ResumeMenu();
    }
}
