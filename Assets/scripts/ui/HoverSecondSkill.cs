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
            var title = secondSkillName.GetComponent<Text>();
            title.text = _skill.name;
            var body = secondSkillDesc.GetComponent<Text>();
            body.text = (_skill.desc ?? string.Empty).Replace("，", "，\n");

            // 九宫格只延展中段。左右边距由预制体固定，沿用原来的正文换行宽度。
            var panel = (RectTransform)secondSkillPop.transform;
            var rect = body.rectTransform;
            var minimum = tipAnchor.rect.size;
            const float maxTextWidth = 396.8f; // 原 620 px 底刷的 64%
            float content = Mathf.Min(maxTextWidth, Mathf.Max(title.preferredWidth, body.preferredWidth) + 2);
            float width = Mathf.Max(minimum.x, Mathf.Ceil(content - rect.sizeDelta.x));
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
