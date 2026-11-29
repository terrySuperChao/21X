using UnityEngine;

public class BarrierPoker : MonoBehaviour
{
    //正面
    public GameObject logo;
    public GameObject career;
    public GameObject rank;
    public GameObject suit;
    public GameObject selected;
    public GameObject face;
    public GameObject back;

    private IPoker _poker;
    // Start is called before the first frame update
    public void loadPokerRes(IPoker poker) {
        this._poker = poker;
        if (this._poker.getRank() > 10)
        {
            this.logo.SetActive(true);
        }
        else {
            this.logo.SetActive(false);
        }
        this.setSelected(false); 
    }

    public IPoker getPoker()
    {
        return this._poker;
    }

    public void setSelected(bool isActive) {
        this.selected.gameObject.SetActive(isActive);
        ImageUnit.loadLogoImage(this.logo, this._poker, isActive);
        ImageUnit.loadSuitImage(this.suit, this._poker, isActive);
        ImageUnit.loadRankImage(this.rank, this._poker, isActive);
        ImageUnit.loadCareerImage(this.career, this._poker, isActive);
    }

    public void setFace() {
        this.back.SetActive(false);
        this.face.SetActive(true);
    }
}
