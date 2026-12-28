using System;
using System.Collections.Generic;
using System.Xml.Linq;
using Unity.VisualScripting;
using UnityEngine;

public class UIMgr : Singleton<UIMgr>
{
    private GameObject _scene = null;
    private GameObject _view = null;
    private GameObject _alert = null;
    private GameObject _tip = null;
    internal bool HasAlert => _alert && _alert.transform.childCount > 0;
    private List<IViewInfo> _viewInfos = null;
    private Dictionary<string,GameObject> _mapViews = new Dictionary<string, GameObject>();
    private sealed class ViewPreload
    {
        public string owner;
        public IViewInfo target;
        public ResourceRequest request;
    }
    private ViewPreload _preload;

    public void init(GameObject scene,string path) {
        _preload = null;
        this._viewInfos = JsonMgr.Instance.readObject<List<IViewInfo>>(path);
        this._scene = scene;
        this.initLayers();
    }

    private void initLayers() {
        this._view = this.newCreateObject("view");
        this._alert = this.newCreateObject("alert");
        this._tip = this.newCreateObject("tip");
        this._view.transform.SetParent(this._scene.transform, false);
        this._alert.transform.SetParent(this._scene.transform, false);
        this._tip.transform.SetParent(this._scene.transform, false);
    }

    private GameObject newCreateObject(string name) {
        GameObject newObject = new GameObject(name);
        Transform newTransform = newObject.transform;
        newTransform.position = Vector3.zero;
        newTransform.rotation = Quaternion.identity;
        newTransform.localScale = Vector3.one;
        return newObject;
    }

    private IViewInfo FindViewInfo(string name)
    {
        foreach (var info in _viewInfos)
            if (info.name == name) return info;
        return null;
    }

    // 只预读资源，不创建页面，不进入 _mapViews 或触发业务生命周期。
    public ResourceRequest PreloadViewAfter(string owner, string target)
    {
        var info = FindViewInfo(target);
        if (info == null || string.IsNullOrEmpty(info.resPath)) return null;
        if (_preload != null && _preload.owner == owner && _preload.target == info)
            return _preload.request;

        var request = Resources.LoadAsync<GameObject>(info.resPath);
        _preload = new ViewPreload { owner = owner, target = info, request = request };
        return request;
    }

    private GameObject GetViewPrefab(IViewInfo info)
    {
        var pending = _preload;
        // 在来源页打开弹窗、刷新自身时保留。下一次同层切页（含改走续局）即释放。
        if (pending != null && info.viewType == pending.target.viewType && info.name != pending.owner)
        {
            _preload = null;
            if (info == pending.target && pending.request != null && pending.request.isDone)
            {
                var prefab = pending.request.asset as GameObject;
                if (prefab) return prefab;
            }
        }
        return Resources.Load<GameObject>(info.resPath);
    }

    public void showView(string name) {
        var tempInfo = FindViewInfo(name);
        if (tempInfo == null) return;

        if (this._mapViews.ContainsKey(name))
        {
            GameObject gameObject = this._mapViews[name];
            IBaseView baseView = gameObject.GetComponent<IBaseView>();
            if (baseView != null)
            {
                baseView.refresh();
            }
        }
        else
        {
            GameObject prefab = GetViewPrefab(tempInfo);
            if (!prefab)
            {
                Debug.LogError($"无法加载界面 {name}，请核对资源路径 {tempInfo.resPath}");
                return;
            }
            GameObject gameObject = UnityEngine.Object.Instantiate(prefab, new Vector3(0, 0, 0), Quaternion.identity);
            gameObject.name = name;
            Transform parent = null;
            if (tempInfo.viewType == (int)ViewType.view)
            {
                parent = this._view.transform;
            }
            else if (tempInfo.viewType == (int)ViewType.alert)
            {
                parent = this._alert.transform;
            }
            else if (tempInfo.viewType == (int)ViewType.tip)
            {
                parent = this._tip.transform;
            }

            if (parent != null)
            {
                Transform viewTransform = gameObject.transform;
                viewTransform.SetParent(parent, false);
                viewTransform.localPosition = Vector3.zero;
                viewTransform.localRotation = Quaternion.identity;
                viewTransform.localScale = Vector3.one;
            }
            
            IBaseView baseView = gameObject.GetComponent<IBaseView>();
            if (baseView != null)
            {
                baseView.init();
                baseView.beforeShow();
                baseView.afterShow();
            }

            string deleteName = "";
            foreach (var key in this._mapViews.Keys)
            {
                for (int i = 0; i < this._viewInfos.Count; i++)
                {
                    IViewInfo viewInfo = this._viewInfos[i];
                    if (viewInfo.viewType == tempInfo.viewType && viewInfo.name == key)
                    {
                        deleteName = key;
                        break;
                    }
                }
                if (deleteName != "") {
                    break;
                }
            }
            
            this.closeView(deleteName);

            this._mapViews[name] = gameObject;
        }
    }

    public void showAlert(string name, object conetnt, Action okAction,Action cancelAction) {
        this.showView(name);
        if (this._mapViews.ContainsKey(name)) {
            IBaseView baseView = this._mapViews[name].GetComponent<IBaseView>();
            if (baseView != null) {
                baseView.setAlert(conetnt, okAction, cancelAction);
            }
        }
    }

    public void showTips(string name, object conetnt) {
        this.showAlert(name,conetnt, () => { }, () => { });
    }

    public void closeView(string name) {
        if (this._mapViews.ContainsKey(name))
        {
            UnityEngine.Object.Destroy(this._mapViews[name]);
            this._mapViews.Remove(name);
        }
    }

    public void refreshView() {
        for (int i = 0; i < this._viewInfos.Count; i++)
        {
            IViewInfo viewInfo = this._viewInfos[i];
            if (viewInfo.viewType == (int)ViewType.view)
            {
                if (this._mapViews.ContainsKey(viewInfo.name)) { 
                    this.closeView(viewInfo.name);
                    this.showView(viewInfo.name);
                    break;
                }
            }
        }
    }
}
