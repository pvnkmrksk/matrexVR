using System;
using UnityEngine;

/// <summary>The live cap is an application display setting; editing never stops acquisition.</summary>
public sealed class RuntimeFrameRateEditor : MonoBehaviour
{
    private static RuntimeFrameRateEditor instance;
    public static bool IsOpen => instance!=null;
    private string value,error;
    private Texture2D background,fieldBg,buttonBg,primaryBg;
    private GUIStyle box,titleStyle,label,field,button,primaryButton;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]private static void Reset()=>instance=null;
    public static void Open()
    {
        if(instance!=null)return;
        var host=new GameObject("Frame rate setting");instance=host.AddComponent<RuntimeFrameRateEditor>();
        instance.value=(MainController.Instance?.TargetFrameRate??Application.targetFrameRate).ToString();
    }
    private void LateUpdate()
    {
        var keyboard=UnityEngine.InputSystem.Keyboard.current;
        if(keyboard?.escapeKey.wasReleasedThisFrame==true)Destroy(gameObject);
    }
    private void OnGUI()
    {
        float scale=Mathf.Min(DesktopDisplay.UiScale,Screen.width/370f,Screen.height/214f);
        if(box==null)
        {
            Font inter=Resources.Load<Font>("ConfigurationUI/Fonts/Inter-Regular");
            Font semibold=Resources.Load<Font>("ConfigurationUI/Fonts/Inter-SemiBold")??inter;
            background=SolidTex(new Color(.071f,.098f,.129f,.98f));
            fieldBg=SolidTex(new Color(.059f,.082f,.110f,1f));
            buttonBg=SolidTex(new Color(.098f,.137f,.180f,1f));
            primaryBg=SolidTex(new Color(.059f,.463f,.431f,1f));
            box=new GUIStyle(GUI.skin.box){normal={background=background}};
            titleStyle=new GUIStyle(GUI.skin.label){font=semibold,fontStyle=FontStyle.Bold,normal={textColor=new Color(.93f,.96f,.98f)}};
            label=new GUIStyle(GUI.skin.label){font=inter,wordWrap=true,normal={textColor=new Color(.75f,.83f,.90f)}};
            field=new GUIStyle(GUI.skin.textField){font=inter,alignment=TextAnchor.MiddleLeft,normal={background=fieldBg,textColor=new Color(.93f,.96f,.98f)},focused={background=fieldBg,textColor=Color.white}};
            button=new GUIStyle(GUI.skin.button){font=inter,normal={background=buttonBg,textColor=new Color(.88f,.93f,.97f)},hover={background=buttonBg,textColor=Color.white}};
            primaryButton=new GUIStyle(button){font=semibold,normal={background=primaryBg,textColor=Color.white},hover={background=primaryBg,textColor=Color.white}};
        }
        titleStyle.fontSize=Mathf.RoundToInt(15*scale);
        label.fontSize=field.fontSize=button.fontSize=primaryButton.fontSize=Mathf.RoundToInt(13*scale);
        var desired=new Rect((Screen.width-350*scale)/2,(Screen.height-194*scale)/2,350*scale,194*scale);
        OperatorOverlayLayout.Reserve("frame-rate-editor",0,desired,out Rect placed,allowOverlapWhenNoSpace:true);
        var area=new Rect(placed.x,Screen.height-placed.yMax,placed.width,placed.height);
        GUI.Box(area,GUIContent.none,box);
        float x=area.x+16*scale,y=area.y+12*scale,w=area.width-32*scale;
        GUI.Label(new Rect(x,y,w,25*scale),"Live Frame-Rate Cap",titleStyle);y+=32*scale;
        int sync=MainController.Instance?.VSyncCount??QualitySettings.vSyncCount;
        bool oldEnabled=GUI.enabled;GUI.enabled=sync==0;
        GUI.SetNextControlName("live-frame-rate-value");
        value=GUI.TextField(new Rect(x,y,100*scale,29*scale),value,12,field);
        GUI.enabled=oldEnabled;
        GUI.Label(new Rect(x+112*scale,y,w-112*scale,32*scale),"FPS · -1 = uncapped",label);y+=38*scale;
        GUI.Label(new Rect(x,y,w,36*scale),sync>0?"VSync is active. It controls presentation timing; change VSync in system settings.":"Applies immediately to this session. Your saved experiment configuration is retained.",label);y+=43*scale;
        if(!string.IsNullOrEmpty(error))GUI.Label(new Rect(x,area.y+160*scale,w,30*scale),error,label);
        GUI.enabled=oldEnabled&&sync==0;
        if(GUI.Button(new Rect(x,y,100*scale,29*scale),"Apply",primaryButton))
        {
            try
            {
                if(!int.TryParse(value,out int target)||(target!=-1&&target<=0))throw new ArgumentException("Use positive FPS or -1.");
                var main=MainController.Instance;
                if(main!=null)main.SetRuntimeFrameRate(target);else Application.targetFrameRate=target;
                Destroy(gameObject);
            }
            catch(Exception failure){error=failure.Message;}
        }
        GUI.enabled=oldEnabled;
        if(GUI.Button(new Rect(area.xMax-116*scale,y,100*scale,29*scale),"Close",button))Destroy(gameObject);
    }
    private static Texture2D SolidTex(Color c)
    {
        var t=new Texture2D(1,1){hideFlags=HideFlags.HideAndDontSave};t.SetPixel(0,0,c);t.Apply();return t;
    }
    private void OnDestroy()
    {
        if(instance==this)instance=null;
        OperatorOverlayLayout.Release("frame-rate-editor");
        foreach(var t in new[]{background,fieldBg,buttonBg,primaryBg})if(t!=null)Destroy(t);
    }
}
