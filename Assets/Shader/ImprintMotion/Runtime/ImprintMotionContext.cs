using UnityEngine;
namespace Miscalculation.Imprint
{
    /// <summary>Owns one material per UI instance. Bind project-owned settings/art;
    /// no screen construction, inventory, input-module replacement, or global shader state.</summary>
    [DisallowMultipleComponent]
    public sealed class ImprintMotionContext:MonoBehaviour,IImprintParameterReceiver
    {
        public ImprintSettings settings;public ImprintArt art;public bool paused;
        ImprintParameters current;Material runtime;float time;Vector4 flowProgress=new Vector4(2,2,2,0);
        public ImprintParameters Parameters {get{if(current==null)Apply(settings?settings.parameters:new ImprintParameters());return current;}}
        public float TimeSeconds=>time;
        // Editor bindings serialize the shared asset reference, never a temporary
        // material clone embedded in the scene. Only the Player owns mutable copies.
        public Material Material {get{if(!Application.isPlaying)return art?art.effectMaterial:null;if(!runtime&&art&&art.effectMaterial){runtime=new Material(art.effectMaterial){name="Imprint instance material"};Configure();}return runtime;}}
        public void Apply(ImprintParameters p){if(p==null)throw new System.ArgumentNullException(nameof(p));p.Validate();current=p.Clone();if(runtime)Configure();}
        /// <summary>Own the three progress values on CPU; never read uninitialized Shader uniforms.</summary>
        public void SetFlowProgress(int slot,float value){if(!Application.isPlaying||slot<0||slot>2)return;value=ImprintMath.Finite(value)?Mathf.Clamp(value,0,2):2;if(flowProgress[slot]==value)return;flowProgress[slot]=value;var m=Material;if(m)m.SetVector("_FlowProgress",flowProgress);}
        public bool Bind(ImprintGraphic target)
        {
            // A mistaken binding must never disable or animate an existing hit Graphic.
            if(!target||target.GetComponent<UnityEngine.UI.Selectable>())return false;
            var material=Material;if(!material)return false;target.material=material;target.raycastTarget=false;
            var canvas=target.GetComponentInParent<Canvas>();if(canvas)canvas.additionalShaderChannels|=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.TexCoord2;
            return true;
        }
        void Configure()
        {
            var p=Parameters;if(!runtime)return;runtime.SetTexture("_Arrival",art.flowArrival);runtime.SetVector("_FlowProgress",flowProgress);
            runtime.SetFloat("_PurplePeriod",p.purplePeriod);runtime.SetFloat("_PurpleStrength",p.purpleStrength);
            runtime.SetFloat("_OrangeBreathPeriod",p.orangeBreathPeriod);runtime.SetFloat("_OrangeBreathStrength",p.orangeBreathStrength);
            runtime.SetFloat("_OrangePeriod",p.orangePeriod);runtime.SetFloat("_OrangeDuration",p.orangeDuration);runtime.SetFloat("_OrangeStrength",p.orangeStrength);
            runtime.SetFloat("_FlowDuration",p.flowDuration);runtime.SetFloat("_FlowStrength",p.flowStrength);runtime.SetFloat("_HalfStrength",p.halfStrength);runtime.SetFloat("_FlowWidth",p.flowWidth);
            runtime.SetFloat("_Reduced",p.reducedMotion?1:0);runtime.SetFloat("_QualityEnabled",p.qualityEnabled?1:0);runtime.SetFloat("_FlowEnabled",p.flowEnabled?1:0);
        }
        void Update()
        {
            if(paused)return;var m=Material;if(!m)return;var p=Parameters;time+=Mathf.Clamp(UnityEngine.Time.unscaledDeltaTime,0,.05f);
            m.SetFloat("_MotionTime",time);m.SetFloat("_BackgroundIntensity",p.backgroundEnabled?p.backgroundOpacity*(1-(p.reducedMotion?0:p.backgroundAmplitude*(.5f-.5f*Mathf.Cos(time*6.283185f/p.backgroundPeriod)))):0);
        }
        void OnDestroy(){if(runtime){if(Application.isPlaying)Destroy(runtime);else DestroyImmediate(runtime);}}
    }
}
