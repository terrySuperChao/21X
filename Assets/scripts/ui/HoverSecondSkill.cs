using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
public class HoverSecondSkill : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
{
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

            // 只在移入时排版。短文用原图尺寸，长说明从底部向上扩展，箭头不动。
            var panel = (RectTransform)secondSkillPop.transform;
            var padding = -body.rectTransform.sizeDelta;
            var minimum = tipAnchor.rect.size;
            body.fontSize = secondSkillName.GetComponent<Text>().fontSize;
            if (body.preferredWidth > minimum.x - padding.x) body.fontSize = 26;
            float width = Mathf.Clamp(Mathf.Ceil(body.preferredWidth) + padding.x + 2, minimum.x, 432);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            float height = Mathf.Max(minimum.y, Mathf.Ceil(body.preferredHeight) + padding.y);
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