using Miscalculation.CharacterLobby;
using Miscalculation.Motion.Common;
using Pb;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class LobbyView : MonoBehaviour, IBaseView
{
    public GameObject[] tabGameObject;
    public GameObject mainSkillName;
    public GameObject mainSkillDesc;
    public GameObject playerRoleDesc;
    public GameObject secondSkillList;
    public GameObject expSlider;
    public GameObject expLevel;
    public GameObject startButton;

    public LobbyController controller;
    public LobbyCommonMotion commonMotion;
    public SelectionDoodleGraphic[] chapterSelections;
    public SelectionDoodleGraphic[] difficultySelections;

    [System.Serializable]
    public struct TabLook
    {
        public Text label;
        public Text selectedLabel;
        public Texture disabledTexture;
        [Tooltip("仅用于大厅页签展示，不写入角色解锁数据")]
        public bool disabled;
    }

    [System.Serializable]
    public struct ChipLayout
    {
        public Vector2 normalOffset;
        public Vector2 hoverOffset;
    }

    public Texture[] tabNormalTextures;
    public Texture[] tabSelectTextures;
    public TabLook[] tabLooks;
    public Vector2 selectedTabOffset;
    public GameObject mainSkillIcon;
    public GameObject descriptionPaper;
    public Text[] difficultyLabels;
    public Texture[] startNormalTextures;
    public Texture[] startHoverTextures;
    public ChipLayout[] chipLayouts;

    public Texture[] secondSkillTextures1; //技能1
    public Texture[] secondSkillTextures2; //技能2
    public Texture[] secondSkillTextures3; //技能3
    public Texture[] secondSkillTextures4; //技能4
    public Texture[] secondSkillTextures5; //技能5
    public Texture[] secondSkillTextures6; //技能6
    public Texture secondSkillLockTexture; //锁住

    private PlayerRole _selectRole = null;

    public void init()
    {
        this.controller.Initialize();
        commonMotion.Initialize(this);
    }

    public void beforeShow()
    {

    }

    public void refresh()
    {

    }

    public void afterShow()
    {
        this.switchTab(0);
        this.onHardClick(0);
    }

    private void switchTab(int index)
    {
        if (index < 0 || index >= tabLooks.Length || tabLooks[index].disabled) return;

        List<PlayerRole> roles = GameStaticConfigMgr.Instance.getPlayerRoleConfig().getPlayerRole();
        if (index >= roles.Count) return;
        for (int i = 0; i < tabGameObject.Length; i++)
        {
            var look = tabLooks[i];
            var button = tabGameObject[i].GetComponentInChildren<Button>();
            var hover = button.GetComponent<HoverImage>();
            bool selected = i == index;
            bool disabled = i >= roles.Count || look.disabled;
            bool available = !disabled && !selected;
            button.interactable = available;
            hover.enabled = available;
            // 页签文字、选中签和命中框彼此独立。换签时清除上一次的悬停图。
            var image = hover.rawImage;
            image.texture = disabled ? look.disabledTexture : selected ? tabSelectTextures[i] : tabNormalTextures[i];
            // 让移出时的恢复图跟随当前状态，避免旧悬停缓存覆盖选中或禁用图。
            hover.updateHover(hover.hoverTexture);
            image.SetNativeSize();
            image.rectTransform.anchoredPosition = selected ? selectedTabOffset : Vector2.zero;
            var roleName = i < roles.Count ? roles[i].name : string.Empty;
            look.label.text = look.selectedLabel.text = roleName;
            look.label.color = disabled ? (Color)new Color32(80, 75, 79, 255) : look.selectedLabel.color;
            look.label.gameObject.SetActive(!selected);
            look.selectedLabel.gameObject.SetActive(selected);
        }
        var role = roles[index];
        updatePlayerRole(role);
        updateDiff(role.id);
        if (_selectRole != null && _selectRole.id != role.id) commonMotion.SwitchTools();
        _selectRole = role;
    }

    private void updatePlayerRole(PlayerRole playerRole) {
        mainSkillIcon.SetActive(playerRole.mainSkills.Count > 0);
        descriptionPaper.SetActive(!string.IsNullOrEmpty(playerRole.desc));
        if (playerRole.mainSkills.Count == 0)
        {
            this.mainSkillName.GetComponent<Text>().text = "";
            this.mainSkillDesc.GetComponent<Text>().text = "";
        }
        else {
            this.mainSkillName.GetComponent<Text>().text = playerRole.mainSkills[0].name;
            this.mainSkillDesc.GetComponent<Text>().text = playerRole.mainSkills[0].desc;
        }

        Texture[] textures;
        switch (playerRole.id) {
            case 1:
                textures = this.secondSkillTextures1;
                break;
            case 2:
                textures = this.secondSkillTextures2;
                break;
            case 3:
                textures = this.secondSkillTextures3;
                break;
            case 4:
                textures = this.secondSkillTextures4;
                break;
            case 5:
                textures = this.secondSkillTextures5;
                break;
            case 6:
                textures = this.secondSkillTextures6;
                break;
            default:
                textures = this.secondSkillTextures1;
                break;
        }

        IRoleStatistics roleStatistics = GameStatisticsMgr.Instance.getRoleStatistics(playerRole.id);
        // 每次遍历固定的展示槽，清掉上一角色的提示和图标，包括没有技能的角色。
        for (int i = 0; i < secondSkillList.transform.childCount; i++)
        {
            GameObject slot = secondSkillList.transform.GetChild(i).gameObject;
            var skill = i < playerRole.secondSkills.Count ? playerRole.secondSkills[i] : null;
            var hover = slot.GetComponent<HoverSecondSkill>();
            hover.setSecondSkill(skill);
            slot.SetActive(skill != null);
            if (skill == null) continue;

            var text = slot.GetComponentInChildren<Text>();
            var image = hover.icon;
            bool unlocked = roleStatistics.level >= skill.unLockLevel;
            image.texture = unlocked ? (i < textures.Length ? textures[i] : null) : secondSkillLockTexture;
            image.enabled = image.texture != null;
            if (image.enabled) image.SetNativeSize();
            text.text = unlocked ? skill.name : "Lv." + skill.unLockLevel + "解锁";
            text.fontSize = unlocked ? 25 : 20;
            text.color = unlocked ? Color.black : new Color(0, 0, 0, .7f);
        }

        // 沿用当前等级对应的配置，超过表长时仍取最后一档。只计算显示比例。
        var thresholds = playerRole.exp;
        int level = roleStatistics.level;
        int requiredExp = thresholds != null && thresholds.Count > 0 && level >= 0
            ? thresholds[Mathf.Min(level, thresholds.Count - 1)] : 0;

        this.playerRoleDesc.GetComponent<Text>().text = playerRole.desc;
        this.expLevel.GetComponent<Text>().text = "Lv." + roleStatistics.level;
        this.expSlider.GetComponent<Slider>().value = requiredExp > 0
            ? Mathf.Clamp01((float)roleStatistics.exp / requiredExp) : 0f;
    }

    private void updateDiff(int playerRoleId) {
        GameProperty gameProperty = GamePropertyMgr.Instance.getGameProperty();

        int index = 0;
        for (int i = 0; i < gameProperty.GameData.DefeatRoles.Count; i++) {
            if (gameProperty.GameData.DefeatRoles[i].Id == playerRoleId) {
                index = i;
                break;
            }
        }
    }

    // 离场只播放一次，黑场完成后再执行原来的返回或开局逻辑。
    private System.Action _afterExit;
    private bool _leaving;

    private void playExit(System.Action onComplete)
    {
        if (_leaving || !isActiveAndEnabled || (controller && controller.Transitioning)) return;
        _leaving = true;
        if (!controller || !controller.isActiveAndEnabled || controller.Current == null)
        {
            onComplete();
            return;
        }
        _afterExit = onComplete;
        controller.ExitCompleted += completeExit;
        controller.PlayExit();
    }

    private void completeExit()
    {
        controller.ExitCompleted -= completeExit;
        var action = _afterExit;
        _afterExit = null;
        action?.Invoke();
    }

    private void OnDisable()
    {
        if (controller) controller.ExitCompleted -= completeExit;
        _afterExit = null;
        _leaving = false;
    }

    public void onReturnClick() {
        playExit(() => UIMgr.Instance.showView("EntryView"));
    }

    public void onStartGameClick() {
        if (_leaving || !isActiveAndEnabled || (controller && controller.Transitioning)) return;
        if (GameDataMgr.Instance.getGameState() == GameState.playing)
        {
            UIMgr.Instance.showAlert("AlertView", "开始新的一局游戏，已保存的内容将被清除，是否确认继续?",
                gotoBarrierView, null);
        }
        else {
            gotoBarrierView();
        }
    }

    public void onTabClick(int parameter) {
        if (_leaving) return;
        this.switchTab(parameter);
    }

    // showView 同步初始化关卡。只在本次开局调用范围内提供交接来源，续局不继承。
    internal bool OpeningBarrier { get; private set; }

    private void gotoBarrierView() {
        if (_leaving || !isActiveAndEnabled) return;
        _leaving = true;
        try
        {
            GameReqMgr.Instance.requestNewGame(this._selectRole.id);
            OpeningBarrier = true;
            UIMgr.Instance.showView(nameof(BarrierView));
        }
        finally
        {
            OpeningBarrier = false;
            if (transform.parent && !transform.parent.Find(nameof(BarrierView))) _leaving = false;
        }
    }

    public void onSwitchLight() {
        if (_leaving) return;
        bool lampOn = this.controller.Current.lampOn;
        this.controller.SetLamp(!lampOn);
    }

    public void onHardClick(int index) {
        if (_leaving || index < 0 || index >= difficultyLabels.Length || index >= chipLayouts.Length ||
            index >= startNormalTextures.Length || index >= startHoverTextures.Length) return;
        for (int i = 0; i < difficultyLabels.Length; i++)
        {
            var label = difficultyLabels[i];
            bool selected = i == index;
            label.color = selected ? Color.white : Color.black;
            if (label.TryGetComponent<LobbyDifficultyShadow>(out var shadow))
                shadow.enabled = selected;
        }
        this.selectOne(this.difficultySelections, index);
        commonMotion.SelectDifficulty(index);
    }

    void selectOne(SelectionDoodleGraphic[] values, int index)
    {
        if (values == null) return;
        for (int i = 0; i < values.Length; i++)
            if (values[i])
            {
                if (i == index)
                    values[i].Play();
                else
                    values[i].Hide();
            }
    }
}
