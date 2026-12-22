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
    }

    public void onNewGameClick() {
        string pageName = Enum.GetName(typeof(PageIndex), PageIndex.LobbyView);
        UIMgr.Instance.showView(pageName);
    }

    public void onContinueClick() {
        GameDataMgr.Instance.setGameState(GameState.playing);
        GamePropertyMgr.Instance.save();

        string pageName = Enum.GetName(typeof(PageIndex), GameDataMgr.Instance.getPageIndex());
        UIMgr.Instance.showView(pageName);
    }

    public void onRuneClick() {

    }

    public void onGalleryClick() {

    }

    public void onHelpClick()
    {

    }

    public void onSettingClick() {
        // 弹层保留主菜单，清除底层焦点以免回车再次提交。
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        UIMgr.Instance.showView("SettingView");
    }

    public void onQuitClick()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
