using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class HoverSecondSkill : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
{
    [Tooltip("技能图案独立倾斜，不改变悬停区域和文字")]
    public RawImage icon;
    [Tooltip("共享锚点的尺寸为短提示框的设计尺寸")]
    public RectTransform tipAnchor;
    public GameObject secondSkillPop;
    public GameObject secondSkillName;
    public GameObject secondSkillDesc;

    private Skill _skill;
    public void setSecondSkill(Skill skill) {
        this._skill = skill;
        if (secondSkillPop) secondSkillPop.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (this.secondSkillPop != null && this._skill != null)
        {   
            this.secondSkillPop.SetActive(true);
            this.secondSkillName.GetComponent<Text>().text = this._skill.name;
            var body = secondSkillDesc.GetComponent<Text>();
            body.text = (_skill.desc ?? string.Empty).Replace("，", "，\n");

            // 笔刷两侧有透明缺口，按正文锚点预留同比例的边距。固定字号，超宽后向上扩展。
            var panel = (RectTransform)secondSkillPop.transform;
            var rect = body.rectTransform;
            float textFraction = Mathf.Max(.01f, rect.anchorMax.x - rect.anchorMin.x);
            var minimum = tipAnchor.rect.size;
            float width = Mathf.Clamp(Mathf.Ceil((body.preferredWidth + 2 - rect.sizeDelta.x) / textFraction), minimum.x, 620);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            float height = Mathf.Max(minimum.y, Mathf.Ceil(body.preferredHeight) - rect.sizeDelta.y);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

            // 锚点随四个斜排技能格移动，底刷、文字和箭头在预制体中一起调整。
            tipAnchor.position = transform.position;
        }
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (this.secondSkillPop != null) {
            this.secondSkillPop.SetActive(false);
        }
    }
}
