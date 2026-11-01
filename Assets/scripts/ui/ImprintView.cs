using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
//印记
public class ImprintView : MonoBehaviour, IBaseView
{
    public Canvas canvas;
    public RectTransform drayLayer;
    public RectTransform baseTargetArea1;
    public RectTransform baseTargetArea2;
    public RectTransform baseTargetArea3;
    public RectTransform triggerTargetArea1;
    public RectTransform triggerTargetArea2;
    public RectTransform triggerTargetArea3;
    public ScrollRect scrollRect;
    public GameObject content;
    public GameObject cardPartPrefab;
    public GameObject cardPartPopup;
    public Miscalculation.Imprint.ImprintController imprintController;
    private CardPartController cardPartController = new CardPartController();
    private List<LongPressCloneSource> longPressItems = new List<LongPressCloneSource>();
    private readonly Dictionary<string, IPart> shaderParts = new Dictionary<string, IPart>();
    public void init()
    {
        this.cardPartController.setDragCallBack(this.clearSelectPart);
    }

    public void beforeShow()
    {

    }

    public void refresh()
    {

    }

    public void afterShow()
    {
        List<BaseEffectInfo> baseEffectInfos = GameStaticConfigMgr.Instance.getBaseEffectConfig().getBaseEffect();
        List<TriggerInfo> triggerInfos = GameStaticConfigMgr.Instance.getTriggerConfig().getTrigger();
        List<IPart> parts = new List<IPart>();

        foreach (BaseEffectInfo part in baseEffectInfos) {
            if(part.getProfession() == 0 || 
               part.getProfession() == PlayerDataMgr.Instance.getRoleId())
            {
                parts.Add(part);
            }
        }

        foreach (TriggerInfo part in triggerInfos)
        {
            if(part.getProfession() == 0 || 
               part.getProfession() == PlayerDataMgr.Instance.getRoleId())
            {
                parts.Add(part);
            }
        }

        
        for (int i = 0; i < parts.Count; i++) {
            GameObject partGameObject = this.createCardPartObject();
            CardPart cardPart = partGameObject.GetComponent<CardPart>();
            cardPart.loadPartImage(parts[i]);

            LongPressCloneSource longPressItem = partGameObject.AddComponent<LongPressCloneSource>();
            longPressItem.dragLayer = this.drayLayer;
            longPressItem.cardPartController = this.cardPartController;
            longPressItem.scrollRect = this.scrollRect;
            longPressItem.partInfo = parts[i];
            this.longPressItems.Add(longPressItem);

            HoverCardPopup hover = partGameObject.AddComponent<HoverCardPopup>();
            hover.popup = this.cardPartPopup.GetComponent<RectTransform>();
        }

        List<RectTransform> baseTargetAreaList = new List<RectTransform>{ this.baseTargetArea1,this.baseTargetArea2,this.baseTargetArea3 };
        List<RectTransform> triggerTargetAreList = new List<RectTransform> { this.triggerTargetArea1, this.triggerTargetArea2, this.triggerTargetArea3 };

        List<IAssembleCard> assembleCards = ImprintDataMgr.Instance.getAssembleCard();
        for (int i = 0; i < assembleCards.Count; i++)
        {
            //基础类
            IPart baseInfo = assembleCards[i].getBaseEffect();
            RectTransform baseTargetArea = baseTargetAreaList[i];
            if (baseTargetArea != null) { 
                this.cardPartController.addCardPartItem(i, baseInfo, baseTargetArea, TargetPart.baseEffect);
                if (baseInfo.getId() > 0) {
                    this.createSelectCardPart(baseTargetArea, baseInfo);
                    this.seLongPressItemState(baseInfo,false);
                }
            }

            //触发类
            IPart trigger = assembleCards[i].getTrigger();
            RectTransform triggerTargetArea = triggerTargetAreList[i];
            if (triggerTargetArea != null){
                this.cardPartController.addCardPartItem(i, trigger, triggerTargetArea, TargetPart.trigger);
                if (trigger.getId() > 0)
                {
                    this.createSelectCardPart(triggerTargetArea, trigger);
                    this.seLongPressItemState(trigger, false);
                }
            }
        }

        this.applyShaderParts(parts, assembleCards);
    }

    //把 afterShow 里同一份配置数据（基础类 + 触发类，已按职业过滤）推给着色器版印记控制器，
    //替换掉原来 ImprintBootstrap 绑定的演示 fixture。已装备的槽位来自 ImprintDataMgr 的装配卡。
    private void applyShaderParts(List<IPart> parts, List<IAssembleCard> assembleCards)
    {
        if (this.imprintController == null) {
            this.imprintController = this.GetComponentInChildren<Miscalculation.Imprint.ImprintController>(true);
        }
        if (this.imprintController == null) return;

        List<Miscalculation.Imprint.ImprintPart> list = new List<Miscalculation.Imprint.ImprintPart>();
        HashSet<int> equippedBase = new HashSet<int>();
        HashSet<int> equippedTrigger = new HashSet<int>();
        this.shaderParts.Clear();

        for (int i = 0; i < assembleCards.Count && i < 3; i++) {
            IPart baseInfo = assembleCards[i].getBaseEffect();
            if (baseInfo != null && baseInfo.getId() > 0) {
                equippedBase.Add(baseInfo.getId());
                this.addShaderPart(list, baseInfo, i);
            }

            IPart trigger = assembleCards[i].getTrigger();
            if (trigger != null && trigger.getId() > 0) {
                equippedTrigger.Add(trigger.getId());
                this.addShaderPart(list, trigger, i);
            }
        }

        for (int i = 0; i < parts.Count; i++) {
            IPart part = parts[i];
            if (part == null || part.getId() <= 0) continue;
            HashSet<int> equipped = part.getTargetPart() == TargetPart.trigger ? equippedTrigger : equippedBase;
            if (equipped.Contains(part.getId())) continue;
            this.addShaderPart(list, part, -1);
        }

        this.imprintController.SetParts(list, new bool[] { true, true, true });

        //装备/拆卸的保存回调，写回逻辑与 CardPartController 一致。
        this.imprintController.Equipped -= this.onShaderEquipped;
        this.imprintController.Equipped += this.onShaderEquipped;
        this.imprintController.Unequipped -= this.onShaderUnequipped;
        this.imprintController.Unequipped += this.onShaderUnequipped;
    }

    private void addShaderPart(List<Miscalculation.Imprint.ImprintPart> list, IPart part, int slot)
    {
        Miscalculation.Imprint.ImprintPart shaderPart = this.toShaderPart(part, slot);
        list.Add(shaderPart);
        this.shaderParts[shaderPart.id] = part;
    }

    //对应 CardPartController.matchTargetAreaPart：写回装配卡，并清掉同槽位里对应关系不成立的另一半。
    private void onShaderEquipped(Miscalculation.Imprint.ImprintPart part)
    {
        if (part == null || part.slot < 0) return;
        ImprintDataMgr.Instance.addPart(part.slot, this.toTargetPart(part.type), part.configId);
        this.clearIncompatibleShaderPart(part);
        GamePropertyMgr.Instance.save();
    }

    //对应 CardPartController.clearTargetAreaPart：把该槽位的配置数据清成 0。
    private void onShaderUnequipped(Miscalculation.Imprint.ImprintPart part, int slot)
    {
        if (part == null || slot < 0) return;
        ImprintDataMgr.Instance.addPart(slot, this.toTargetPart(part.type), 0);
        GamePropertyMgr.Instance.save();
    }

    private void clearIncompatibleShaderPart(Miscalculation.Imprint.ImprintPart part)
    {
        if (this.imprintController == null || this.imprintController.Inventory == null) return;
        Miscalculation.Imprint.ImprintPart counterpart = this.imprintController.Inventory.At(part.slot, 1 - part.type);
        if (counterpart == null) return;

        IPart current;
        IPart other;
        if (!this.shaderParts.TryGetValue(part.id, out current)) return;
        if (!this.shaderParts.TryGetValue(counterpart.id, out other)) return;
        if (current == null || other == null) return;

        string otherBase = other.getCorrespondBase() ?? "";
        string currentBase = current.getCorrespondBase() ?? "";
        bool broken = other.getTargetPart() == TargetPart.trigger
            ? otherBase.IndexOf(current.getBelongBase() ?? "") == -1
            : currentBase.IndexOf(other.getBelongBase() ?? "") == -1;
        if (broken) this.imprintController.Release(counterpart);
    }

    private TargetPart toTargetPart(int type)
    {
        return type == 0 ? TargetPart.baseEffect : TargetPart.trigger;
    }

    //type 0 = 基础类（上半印），type 1 = 触发类（下半印）；stamp 图标资源只有 01/02 两套，用 id 奇偶稳定取一个。
    private Miscalculation.Imprint.ImprintPart toShaderPart(IPart part, int slot)
    {
        bool trigger = part.getTargetPart() == TargetPart.trigger;
        int quality = 0;
        if (part is BaseEffectInfo baseEffect) {
            quality = baseEffect.Quality;
        }
        else if (part is TriggerInfo triggerInfo) {
            quality = triggerInfo.Quality;
        }

        return new Miscalculation.Imprint.ImprintPart
        {
            id = (trigger ? "trigger:" : "base:") + part.getId(),
            configId = part.getId(),
            type = trigger ? 1 : 0,
            quality = Mathf.Clamp(quality, 0, 4),
            icon = Mathf.Abs(part.getId()) % 2,
            order = part.getId(),
            slot = slot
        };
    }

    private GameObject createCardPartObject()
    {
        GameObject partGameObject = UnityEngine.Object.Instantiate(this.cardPartPrefab);
        partGameObject.transform.SetParent(this.content.transform, false);
        return partGameObject;
    }

    private void createSelectCardPart(Transform targetArea,IPart partInfo) {
        GameObject partGameObject = UnityEngine.Object.Instantiate(this.cardPartPrefab);
        partGameObject.transform.SetParent(targetArea, false);
        partGameObject.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;

        CardPart cardPart = partGameObject.GetComponent<CardPart>();
        cardPart.loadPartImage(partInfo);

        HoverCardPopup hover = partGameObject.AddComponent<HoverCardPopup>();
        hover.popup = this.cardPartPopup.GetComponent< RectTransform>();
    }

    //设置列表已经被选中的item不可操作
    private void seLongPressItemState(IPart partInfo, bool disable) {
        for (int i = 0; i < this.longPressItems.Count; i++) {
            if (this.longPressItems[i].partInfo == partInfo) {
                this.longPressItems[i].setEnable(disable);
                break;
            }
        }
    }

    // Start is called before the first frame update
    void Start()
    {
        EventDispatcher.Instance.on(GameConst.EXIT_PAGE, this.exitPageHandle);
    }

    private void OnDestroy()
    {
        EventDispatcher.Instance.off(GameConst.EXIT_PAGE, this.exitPageHandle);
    }

    // Update is called once per frame
    void Update()
    {

    }

    public void exitPageHandle(params System.Object[] obj)
    {
        string pageName = Enum.GetName(typeof(PageIndex), GameDataMgr.Instance.getPageIndex());
        UIMgr.Instance.showView(pageName);
    }

    public void onExitClick()
    {
        GameReqMgr.Instance.requestExitPage();
        GameMessage.Instance.setHandleMessageComplete();
    }

    public void onBaseEffectClick(int index) {
        this.clearSelectPart(index, TargetPart.baseEffect);
    }

    public void onTriggerClick(int index) {
        this.clearSelectPart(index, TargetPart.trigger);
    }

    private void clearSelectPart(int index, TargetPart targetType) {
        Transform transform = this.cardPartController.getTargetArea(index, targetType);
        if (transform != null)
        {
            for (int j = transform.childCount - 1; j >= 0; j--)
            {
                Destroy(transform.GetChild(j).gameObject);
            }
            IPart partInfo = this.cardPartController.getTargetAreaPart(index, targetType);
            if (partInfo != null) {
                this.seLongPressItemState(partInfo,true);
                this.cardPartController.clearTargetAreaPart(partInfo);
            }
        }
    }
}
