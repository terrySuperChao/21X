using UnityEngine;

public class Poker : MonoBehaviour
{
    //正面
    public GameObject foreNode;
    public GameObject logo;
    public GameObject career;
    public GameObject selected;
    public GameObject rank;
    public GameObject suit;

    //背面
    public GameObject backNode;
    public GameObject background;

    private IPoker _poker;
    // Start is called before the first frame update
    void Start()
    {
        EventDispatcher.Instance.on(GameConst.FLIPPOKER, this.flipOver);
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    private void OnDestroy()
    {
        EventDispatcher.Instance.off(GameConst.FLIPPOKER, this.flipOver);
    }

    public void loadPokerRes(IPoker poker) {
        this._poker = poker;
        if (poker == null || poker.isBack()) {
            return;
        }
            
        this.backNode.SetActive(false);
        this.foreNode.SetActive(true);

        ImageUnit.loadLogoImage(this.logo, poker);
        ImageUnit.loadSuitImage(this.suit, poker);
        ImageUnit.loadRankImage(this.rank, poker);
    }

    private void flipOver(params System.Object[] obj) {
        if (_poker != null && _poker.isBack()) {
            _poker.setBack(false);
            this.loadPokerRes(_poker);
        }
    }

    public void loadBackPoker() {
        ImageUnit.loadBackImage(this.background);
        this.backNode.SetActive(true);
        this.foreNode.SetActive(false);
    }

    public IPoker getPoker() {
        return _poker;
    }
}
