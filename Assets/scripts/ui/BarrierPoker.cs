using Miscalculation.CharacterLobby;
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

    public void setLobbySceneItem(LobbyController controller) {
        this.addLobbySceneItem(this.logo, controller);
        this.addLobbySceneItem(this.career, controller);
        this.addLobbySceneItem(this.rank, controller);
        this.addLobbySceneItem(this.suit, controller);
        this.addLobbySceneItem(this.selected, controller);
        this.addLobbySceneItem(this.face, controller);
        this.addLobbySceneItem(this.back, controller);
    }

    private void addLobbySceneItem(GameObject gameObject, LobbyController controller) {
        //重复进入/刷新牌面时会多次调用，避免重复挂同一组件
        if (gameObject.GetComponent<LobbySceneItem>() != null) {
            return;
        }
        LobbySceneItem item = gameObject.AddComponent<LobbySceneItem>();
        item.target = gameObject.GetComponent<UnityEngine.UI.Image>();
        item.controller = controller;
    }
}
