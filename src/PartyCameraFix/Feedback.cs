using System;
using System.Collections.Generic;
using UnityEngine;

public enum Feedback {Info,Success,Error}

// Status messages, "why is this disabled" reasons, and success messages that are only shown
// after the game state confirms the action (inventory count rose, dice result arrived, ...).
public partial class PartyCameraFix {
    class PendingAction {
        public Func<bool> Done;
        public string Success, Failure;
        public float Deadline;
    }

    readonly List<PendingAction> pending=new List<PendingAction>();
    readonly List<string> history=new List<string>();
    Feedback statusKind;
    GUIStyle reasonStyle, statusStyle;

    static readonly Color InfoColor=new Color(0.75f,0.94f,1f), SuccessColor=new Color(0.55f,0.95f,0.55f), ErrorColor=new Color(1f,0.6f,0.5f);

    void Note(string message) {Note(message,Feedback.Info);}

    void Note(string message,Feedback kind) {
        status=message; statusKind=kind; until=Time.unscaledTime+5;
        history.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"  "+message);
        if(history.Count>6) history.RemoveAt(history.Count-1);
        if(kind==Feedback.Error) LoggerInstance.Warning(message); else LoggerInstance.Msg(message);
    }

    // Shows "waiting" now and the success text only when done() becomes true; otherwise the failure text after the timeout.
    void Confirm(string waiting,Func<bool> done,string success,string failure,float timeout=6f) {
        try {
            if(done()) {Note(success,Feedback.Success); return;}
        } catch {}
        Note(waiting,Feedback.Info);
        pending.Add(new PendingAction{Done=done,Success=success,Failure=failure,Deadline=Time.unscaledTime+timeout});
    }

    void UpdatePending() {
        for(int i=pending.Count-1;i>=0;i--) {
            var action=pending[i];
            bool done=false;
            try {done=action.Done();} catch {}
            if(done) {pending.RemoveAt(i); Note(action.Success,Feedback.Success);}
            else if(Time.unscaledTime>action.Deadline) {pending.RemoveAt(i); Note(action.Failure,Feedback.Error);}
        }
    }

    void PrepareFeedbackStyles() {
        if(reasonStyle!=null) return;
        reasonStyle=new GUIStyle(GUI.skin.label){fontSize=12,wordWrap=true,fontStyle=FontStyle.Italic};
        reasonStyle.normal.textColor=new Color(1f,0.78f,0.45f);
        statusStyle=new GUIStyle(GUI.skin.box){fontSize=13,wordWrap=true,alignment=TextAnchor.MiddleLeft};
    }

    // A button that is greyed out with a visible reason when blocked is not null.
    bool Act(string label,string blocked,params GUILayoutOption[] options) {
        bool old=GUI.enabled;
        GUI.enabled=old && blocked==null;
        bool clicked=GUILayout.Button(label,options);
        GUI.enabled=old;
        if(blocked!=null) GUILayout.Label("Unavailable: "+blocked,reasonStyle);
        return clicked && blocked==null;
    }

    void Reason(string text) {GUILayout.Label(text,reasonStyle);}

    void DrawStatusLine() {
        if(string.IsNullOrEmpty(status) || Time.unscaledTime>until+25) return;
        Color old=GUI.contentColor;
        GUI.contentColor=statusKind==Feedback.Success ? SuccessColor : statusKind==Feedback.Error ? ErrorColor : InfoColor;
        GUILayout.Box(status,statusStyle,GUILayout.ExpandWidth(true));
        GUI.contentColor=old;
    }

    // The game confirms a dice result by calling BoardPlayer.HitDice when it runs the queued ActionHitDice.
    static BoardPlayer lastDicePlayer;
    static int lastDiceValue, diceSequence;

    [HarmonyLib.HarmonyPatch(typeof(BoardPlayer),"HitDice")]
    public static class DiceResult {
        public static void Postfix(BoardPlayer __instance,int rolled_number) {
            lastDicePlayer=__instance; lastDiceValue=rolled_number; diceSequence++;
        }
    }
}
