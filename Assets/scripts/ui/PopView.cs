using System;
using UnityEngine;
using UnityEngine.UI;

public class PopView : MonoBehaviour, IBaseView
{
    private BarrierView barrier;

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
        if (barrier && barrier.InputLocked) return;
        UIMgr.Instance.closeView(this.gameObject.name);
    }

    public void onSettingClick() {
        if (barrier && barrier.InputLocked) return;
        UIMgr.Instance.closeView(this.gameObject.name);
        UIMgr.Instance.showView("SettingView");
    }

    public void onHomeClick() {
        if (barrier && barrier.InputLocked) return;
        GameReqMgr.Instance.requestReturnHome();
        UIMgr.Instance.closeView(this.gameObject.name);

        string pageName = Enum.GetName(typeof(PageIndex), PageIndex.EntryView);
        if (barrier) barrier.playExitTo(pageName);
        else UIMgr.Instance.showView(pageName);
    }

    public void onSaveClick() {
        if (barrier && barrier.InputLocked) return;
        GameReqMgr.Instance.requestSaveFile();
        UIMgr.Instance.closeView(this.gameObject.name);
        UIMgr.Instance.showTips("TipsView", "保存成功");
    }
}
