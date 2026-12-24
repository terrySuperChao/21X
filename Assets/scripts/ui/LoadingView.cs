using System;
using System.Collections;
using UnityEngine;

public class LoadingView : MonoBehaviour,IBaseView
{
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
        StartCoroutine(gotoLobbyView());
    }


    private static PageIndex Destination()
    {
        var game = GameDataMgr.Instance;
        return game.getGameState() == GameState.idle ? PageIndex.EntryView : game.getPageIndex();
    }

    private IEnumerator gotoLobbyView()
    {
        // 利用原有加载时间预读大厅。存档直接恢复局内页面时不启动预读。
        var ui = UIMgr.Instance;
        var request = Destination() == PageIndex.EntryView
            ? ui.PreloadViewAfter(nameof(PageIndex.EntryView), nameof(PageIndex.LobbyView))
            : null;

        yield return new WaitForSeconds(1.0f);
        if (request != null && !request.isDone && Destination() == PageIndex.EntryView)
            yield return request;

        // 按原切页时机重新读档内目标，预取结果不参与导航决策。
        ui.showView(Enum.GetName(typeof(PageIndex), Destination()));
    }

        // Start is called before the first frame update
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
