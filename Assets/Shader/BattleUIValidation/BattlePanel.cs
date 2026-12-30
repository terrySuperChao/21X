using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Miscalculation.Motion.DebugConsole;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Miscalculation.BattleUI.Validation
{
    public sealed class BattlePanel : MonoBehaviour
    {
        static readonly Color Cyan = new Color(.58f,.85f,.89f);
        static readonly Color Field = new Color(.17f,.20f,.25f);
        const string SavedKey = "Miscalculation.BattleUI.1.LastPreset";
        static readonly string[] Tabs = {"交互","发牌","数值","火机","环境","画圈"};
        [Serializable]
        sealed class Binding
        {
            public int index;
            public Slider slider;
            public TMP_InputField input;
            public BattleParameter Spec => BattleParameter.All[index];
        }

        enum ActionId
        {
            Close, Reference, Live, Circle, SwapTurn, ToggleFlip, Deal, Hit, Point13, Point21,
            Bust, Resource, StatDelta, Damage, Shadow, Ice, Import, Export, Save, Undo, Defaults
        }

        [Serializable]
        sealed class ActionBinding { public Button button; public ActionId id; }
        [SerializeField] List<ActionBinding> commands = new List<ActionBinding>();
        [SerializeField] List<Binding> bindings = new List<Binding>();
        [SerializeField] RectTransform[] pages = new RectTransform[Tabs.Length];
        [SerializeField] Image[] tabImages = new Image[Tabs.Length];
        [SerializeField] Button[] tabButtons = new Button[Tabs.Length];
        BattleTable table;
        [SerializeField] RectTransform panel;
        [SerializeField] TextMeshProUGUI status, flipLabel;
        [SerializeField] TMP_InputField circleColor;
        string previousImport;
        public bool Visible => panel && panel.gameObject.activeSelf;

        public RectTransform PanelRoot => panel;

        public void Initialize(BattleTable owner)
        {
            table = owner;
            for (int index = 0; index < tabButtons.Length; index++)
            {
                int tab = index;
                tabButtons[index].onClick.AddListener(() => Show(tab));
            }
            foreach (var command in commands)
                command.button.onClick.AddListener(() => RunCommand(command.id));
            foreach (var binding in bindings)
            {
                binding.slider.onValueChanged.AddListener(value => Write(binding,value));
                binding.input.onEndEdit.AddListener(value => {
                    if (float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out float number)) Write(binding,number);
                    else Refresh(binding);
                });
            }
            circleColor.onEndEdit.AddListener(EditCircleColor);
            Show(0);
            if (!System.Environment.CommandLine.Contains("-battleProbe") && PlayerPrefs.HasKey(SavedKey))
                ImportText(PlayerPrefs.GetString(SavedKey),false);
            Refresh();
            SetVisible(false);
        }

        void EditCircleColor(string raw)
        {
            if (!BattlePreset.TryCircleColor(raw,out var hex))
            {
                circleColor.SetTextWithoutNotify(table.Preset.circleColor);
                Report("未修改，请输入 #RRGGBB。");
                return;
            }
            table.Preset.circleColor=hex;
            circleColor.SetTextWithoutNotify(hex);
            table.ApplyCirclePreset();
            Report("当前修改尚未保存。");
        }

        void RunCommand(ActionId action)
        {
            switch (action)
            {
                case ActionId.Close: SetVisible(false); break;
                case ActionId.Reference: table.SetPreview(true); break;
                case ActionId.Live: table.SetPreview(false); break;
                case ActionId.Circle: table.PreviewCircle(); break;
                case ActionId.SwapTurn: table.OnStop(); break;
                case ActionId.ToggleFlip: ToggleFlightFlip(); break;
                case ActionId.Deal: table.PreviewDealSequence(); break;
                case ActionId.Hit: table.OnHit(); break;
                case ActionId.Point13: table.PreviewPoint(13); break;
                case ActionId.Point21: table.PreviewPoint(21); break;
                case ActionId.Bust: table.PreviewPoint(26); break;
                case ActionId.Resource: table.PreviewResources(); break;
                case ActionId.StatDelta: table.PreviewStatDeltas(); break;
                case ActionId.Damage: table.PreviewHealthDamage(); break;
                case ActionId.Shadow: table.PreviewTableShadow(); break;
                case ActionId.Ice: table.PreviewGlassIce(); break;
                case ActionId.Import: Choose(false); break;
                case ActionId.Export: Choose(true); break;
                case ActionId.Save: Save(); break;
                case ActionId.Undo: UndoImport(); break;
                case ActionId.Defaults:
                    table.UsePreset(table.Factory());
                    Refresh();
                    Report("已恢复出厂参数，尚未保存。");
                    break;
            }
        }

        void ToggleFlightFlip()
        {
            var flip=table.Preset.deal.flip;
            bool enable=flip.mode!="duringFlight";
            if (enable) flip.style="centerFold";
            flip.mode=enable?"duringFlight":"afterLand";
            Refresh();
            Report("当前修改尚未保存。");
        }

        void Write(Binding binding,float value)
        {
            binding.Spec.Write(table.Preset,value);
            if (binding.Spec.Group==5) table.ApplyCirclePreset();
            Refresh(binding);
            Report("当前修改尚未保存。");
        }

        void Refresh()
        {
            foreach(var binding in bindings) Refresh(binding);
            flipLabel.text=table.Preset.deal.flip.mode=="duringFlight"?"飞行中翻到正面：开":"飞行中翻到正面：关";
            circleColor.SetTextWithoutNotify(table.Preset.circleColor);
        }
        void Refresh(Binding item)
        {
            item.slider.SetValueWithoutNotify(item.Spec.Read(table.Preset));
            item.input.SetTextWithoutNotify(item.Spec.Display(table.Preset));
        }

        void Show(int tab)
        {
            for (int index=0;index<pages.Length;++index)
            {
                pages[index].gameObject.SetActive(index==tab);
                tabImages[index].color=index==tab ? new Color(.19f,.33f,.38f) : Field;
            }
        }

        public void SetVisible(bool value)
        {
            if (value && table && !table.CanUsePreview) return;
            panel.gameObject.SetActive(value);
            if(value) panel.SetAsLastSibling();
        }
        void Update() { if (Input.GetKeyDown(KeyCode.F1)) SetVisible(!Visible); }
        void Report(string text)
        {
            status.text=text;
            status.color=text.StartsWith("未")?new Color(1,.63f,.59f):Cyan;
        }

        public bool ImportText(string json,bool allowUndo=true)
        {
            if(!BattlePreset.TryRead(json,out var loaded,out var error)) { Report("未导入："+error); return false; }
            if(allowUndo) previousImport=table.Preset.Write();
            table.UsePreset(loaded);
            Refresh();
            Report(allowUndo?"已导入，尚未保存。":"已恢复上次保存。");
            return true;
        }

        public void UndoImport()
        {
            if(previousImport==null) { Report("没有可撤销的导入。"); return; }
            string json=previousImport;
            previousImport=null;
            if(ImportText(json,false)) Report("已撤销导入，尚未保存。");
        }

        void Choose(bool save)
        {
            try
            {
                string path=GlobalMotionFileDialog.Choose(save,Application.persistentDataPath,
                    save?"BattleUI-v"+BattlePreset.Version+".json":"");
                if(string.IsNullOrEmpty(path)) return;
                if(save) { File.WriteAllText(path,table.Preset.Write()); Report("已导出："+Path.GetFileName(path)); }
                else ImportText(File.ReadAllText(path));
            }
            catch(Exception error) { Report("未完成："+error.Message); }
        }

        void Save()
        {
            PlayerPrefs.SetString(SavedKey,table.Preset.Write());
            PlayerPrefs.Save();
            Report("已保存为此电脑的启动参数。");
        }
    }
}
