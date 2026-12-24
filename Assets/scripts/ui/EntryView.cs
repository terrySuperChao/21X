using System;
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
    private bool InputLocked => !isActiveAndEnabled || (transition && transition.Transitioning);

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

        transition.PlayExit(() => UIMgr.Instance.showView(pageName));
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
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
