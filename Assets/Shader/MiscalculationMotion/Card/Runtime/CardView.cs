using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.Motion.Card
{
    [DisallowMultipleComponent]
    public sealed class CardView : MonoBehaviour
    {
        public RectTransform motionRoot;
        public RectTransform impactVisual;
        public Image faceImage;
        public Image backImage;
        [Tooltip("可选的独立牌面内容，随翻面一起显隐。")]
        public GameObject faceContent;
        public void ShowBack() => SetFace(false);
        public void ShowFace() => SetFace(true);

        void SetFace(bool visible)
        {
            if (backImage) backImage.enabled = !visible;
            if (faceImage) faceImage.enabled = visible;
            if (faceContent) faceContent.SetActive(visible);
        }
    }
}
