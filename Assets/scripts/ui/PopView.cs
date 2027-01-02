using System;
using System.Collections;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

public class PopView : MonoBehaviour, IBaseView
{
    private BarrierView barrier;
    private bool quitting;
    private bool showingFailure;
    private bool InputLocked => quitting || (barrier && barrier.InputLocked);

    public void init()
    {
        // 详情菜单由多个界面共用，只绑定同一 UI 根下当前打开的关卡。
        var root = transform.parent ? transform.parent.parent : null;
        var source = root ? root.Find("view/BarrierView") : null;
        barrier = source ? source.GetComponent<BarrierView>() : null;
    }

    public void beforeShow()
    {
        
    }

    public void refresh()
    {
        
    }

    public void afterShow()
    {
       
    }

    // Start is called before the first frame update
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void onContinueClick() {
        if (InputLocked) return;
        UIMgr.Instance.closeView(this.gameObject.name);
    }

    public void onSettingClick() {
        if (InputLocked) return;
        UIMgr.Instance.closeView(this.gameObject.name);
        UIMgr.Instance.showView("SettingView");
    }

    public void onHomeClick() {
        if (InputLocked) return;
        GameReqMgr.Instance.requestReturnHome();
        UIMgr.Instance.closeView(this.gameObject.name);

        string pageName = Enum.GetName(typeof(PageIndex), PageIndex.EntryView);
        if (barrier) barrier.playExitTo(pageName);
        else UIMgr.Instance.showView(pageName);
    }

    public void onSaveClick() {
        if (InputLocked) return;
        quitting = true;
        try
        {
            // 原有请求同步写盘。不要走返回主菜单的逻辑，保留游戏当前页面和进行状态。
            GameReqMgr.Instance.requestSaveFile();
        }
        catch (Exception ex)
        {
            quitting = false;
            Debug.LogWarning("保存失败，已取消退出。 " + ex);
            if (!showingFailure) StartCoroutine(ShowSaveFailure());
            return;
        }

        var events = EventSystem.current;
        if (events && !events.alreadySelecting) events.SetSelectedGameObject(null);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
        if (isActiveAndEnabled) StartCoroutine(ResumeIfQuitCancelled());
#endif
    }

    private IEnumerator ResumeIfQuitCancelled()
    {
        // 与主菜单一致。平台若否决退出，仍能继续操作菜单。
        yield return null;
        yield return null;
        quitting = false;
    }

    private IEnumerator ShowSaveFailure()
    {
        // TipsView 与本菜单同层，会替换菜单。直接用原按钮提示并保留重试入口。
        var label = transform.Find("root/GameObject/saveBtn/Text")?.GetComponent<Text>();
        if (!label) yield break;
        showingFailure = true;
        string original = label.text;
        label.text = "保存失败";
        yield return new WaitForSecondsRealtime(2f);
        if (label) label.text = original;
        showingFailure = false;
    }
}
