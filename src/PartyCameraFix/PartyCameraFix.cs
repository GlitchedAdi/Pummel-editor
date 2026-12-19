using UnityEngine;
using MelonLoader;
using SchummelPartie.module;
using SchummelPartie.module.modules;
[assembly: MelonInfo(typeof(PartyCameraFix), "Party Camera Fix", "1.1.0", "Local")]
[assembly: MelonGame("Rebuilt Games", "Pummel Party")]
public partial class PartyCameraFix : MelonMod {
    Camera cam;
    Vector3 pos, original;
    Quaternion rot, originalRot;
    bool applied, requested, f11, wasNative;
    ModuleDebug debug;
    string status;
    float until;

    public override void OnInitializeMelon() {
        originalFps=Application.targetFrameRate;
        Camera.onPreCull += Before;
        Camera.onPostRender += After;
        LoggerInstance.Msg("Camera ready: F11 or Ctrl+F8");
    }
    public override void OnDeinitializeMelon() {
        Restore();
        Camera.onPreCull -= Before;
        Camera.onPostRender -= After;
        if(state!=null) PersistNow();
    }
    public override void OnApplicationQuit() {
        if(state!=null) PersistNow();
    }
    [HarmonyLib.HarmonyPatch(typeof(ModuleFinder), "OnGUI")]
    public static class FinderGuard {
        public static bool Prefix() {
            var finder=GameManager.Minigame as FinderController;
            if(!finder) return true;
            if(finder.players!=null)
                foreach(var p in finder.players)
                    if(p && p.IsOwner && p.GamePlayer!=null && !p.GamePlayer.IsAI) return true;
            return false;
        }
    }
    void Restore() {
        if (applied && cam) cam.transform.SetPositionAndRotation(original,originalRot);
        applied=false;
    }
    void Before(Camera c) {
        if (!cam || c!=cam || applied) return;
        original=c.transform.position;
        originalRot=c.transform.rotation;
        applied=true;
        c.transform.SetPositionAndRotation(pos,rot);
    }
    void After(Camera c) { if (cam==c) Restore(); }
    public override void OnUpdate() {
        Restore();
        EnsureState();
        UpdatePending();
        UpdatePractice();
        PersistIfChanged();
        UpdateCursorHold();
        SelfTestUpdate();
        if(!unlockChecked && UnlocksManager.Instance) {
            unlockChecked=true;
            string request=System.IO.Path.Combine("UserData","unlock-cosmetics.request");
            if(System.IO.File.Exists(request)) {
                UnlockCosmetics();
                System.IO.File.Move(request,request+".done");
            }
        }
        if(debug==null) debug=ModuleManager.Modules.Find(m=>m is ModuleDebug) as ModuleDebug;
        if(debug!=null && GameManager.DEBUGGING!=debug.Enabled) {
            GameManager.DEBUGGING=debug.Enabled;
            LoggerInstance.Msg("Debug synced: "+debug.Enabled);
        }
        f11=Input.GetKeyDown(KeyCode.F11);
        requested=cameraButton || f11 || (Input.GetKeyDown(KeyCode.F8) && (Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)));
    }
    public override void OnLateUpdate() {
        cameraButton=false;
        if(requested) {
            requested=false;
            var native=UnityEngine.Object.FindObjectOfType<NoClipCam>();
            if(native && native.active && native.isActiveAndEnabled) {
                wasNative=true; cam=null; Note("Game free camera active - F11 to exit"); return;
            }
            if(cam) { cam=null; Note("Free camera off"); return; }
            if(f11 && wasNative) {
                wasNative=false; Note("Game camera restored - Ctrl+F8 for alternate camera"); return;
            }
            cam=Camera.main;
            if(!cam || !cam.isActiveAndEnabled) {
                cam=null;
                foreach(Camera c in Camera.allCameras)
                    if(c.targetTexture==null && !c.orthographic && (!cam || c.depth<cam.depth)) cam=c;
            }
            if(!cam) { Note("No gameplay camera found",Feedback.Error); return; }
            pos=cam.transform.position; rot=cam.transform.rotation;
            Note("Free camera on: "+cam.name,Feedback.Success);
        }
        if(!cam) return;
        if(!cam.isActiveAndEnabled) { cam=null; return; }
        float dt=Mathf.Min(Time.unscaledDeltaTime,0.05f);
        rot=Quaternion.AngleAxis(Axis(KeyCode.RightArrow,KeyCode.LeftArrow)*90*dt,Vector3.up)*rot*Quaternion.AngleAxis(Axis(KeyCode.DownArrow,KeyCode.UpArrow)*90*dt,Vector3.right);
        pos+= (rot*new Vector3(Axis(KeyCode.D,KeyCode.A),0,Axis(KeyCode.W,KeyCode.S))+Vector3.up*Axis(KeyCode.E,KeyCode.Q))*dt*(Input.GetKey(KeyCode.LeftShift)?30:8);
    }
    // Implemented only in builds made with Build.ps1 -SelfTest.
    partial void SelfTestUpdate();
    int Axis(KeyCode a,KeyCode b) {return (Input.GetKey(a)?1:0)-(Input.GetKey(b)?1:0);}
    bool panelOpen, cameraButton;
    int tab;
    Vector2 scroll;
    bool unlockChecked;
    void UnlockCosmetics() {
        var manager=UnlocksManager.Instance;
        int count=0;
        foreach(CosmeticType type in System.Enum.GetValues(typeof(CosmeticType))) {
            var locked=manager.GetCachedLockedCosmeticsOfType(type).ToArray();
            foreach(var cosmetic in locked) {
                manager.UnlockCosmetic(cosmetic,new UnlockableCost());
                if(manager.IsCosmeticUnlocked(cosmetic)) count++;
            }
        }
        Note("Unlocked "+count+" local cosmetics",count>0?Feedback.Success:Feedback.Info);
    }
    int boardAction;
    BoardPlayer recipient;
    bool quietItems=true;
    string itemSearch="";

    // The local player who may pick a dice result now: on their turn, or during the turn-order roll.
    static BoardPlayer DicePlayer(GameBoardController board) {
        var current=board.CurPlayer;
        if(current && current.IsRollingDice) return current;
        foreach(var p in board.BoardPlayers)
            if(p && p.IsRollingDice && p.IsOwner && p.GamePlayer!=null && !p.GamePlayer.IsAI) return p;
        return current;
    }

    // Why the dice buttons are unavailable, or null when the local player may pick a result now.
    string DiceBlocker(BoardPlayer player) {
        if(!player || player.GamePlayer==null) return "Waiting for a turn";
        if(player.GamePlayer.IsAI) return "Bot's turn ("+player.GamePlayer.Name+"). Wait for your turn";
        if(!player.IsOwner) return player.GamePlayer.Name+"'s turn. Wait for your turn";
        if(!player.IsRollingDice) return "Wait for your dice";
        // IsRollingDice stays true while the map is open; rolling then left the turn stuck.
        return BusyReason(player) ?? BoardBusyReason(GameManager.Board);
    }

    void DrawBoard() {
        if(GUILayout.Button("Toggle free camera")) cameraButton=true;
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("15 FPS")) {Application.targetFrameRate=15; Note("Frame rate limited to 15 FPS",Feedback.Success);}
        if(GUILayout.Button("Restore FPS")) {Application.targetFrameRate=originalFps; Note("Frame rate restored",Feedback.Success);}
        GUILayout.EndHorizontal();
        var board=GameManager.Board;
        if(!board || !board.IsInitialized) {
            boardAction=0;
            recipient=null;
            Reason("Start a board match to use these controls.");
            return;
        }
        if(GameManager.partyGameMode==PartyGameMode.MinigamesOnly) {Reason("This is a Minigames Only match. Board controls apply to board matches."); return;}
        var player=board.CurPlayer;
        bool host=ZP.Net.NetSystem.IsServer;
        GUILayout.Label(player && player.GamePlayer!=null ? "Current turn: "+player.GamePlayer.Name+(player.GamePlayer.IsAI?" (bot)":"") : "Waiting for a turn",panelHint);
        GUILayout.Label("Choose dice result",panelHint);
        var roller=DicePlayer(board);
        string diceBlocked=DiceBlocker(roller);
        bool old=GUI.enabled;
        GUI.enabled=old && diceBlocked==null;
        for(int row=0;row<2;row++) {
            GUILayout.BeginHorizontal();
            for(int col=1;col<=5;col++) {
                int value=row*5+col;
                if(GUILayout.Button(value.ToString()) && diceBlocked==null) QueueDice(board,roller,value);
            }
            GUILayout.EndHorizontal();
        }
        GUI.enabled=old;
        if(diceBlocked!=null) Reason("Dice: "+diceBlocked);
        string hostBlocked=host ? null : "Host only";
        GUILayout.BeginHorizontal();
        bool wasEnabled=GUI.enabled;
        GUI.enabled=wasEnabled && host;
        if(GUILayout.Button("Slow motion") && host) {Time.timeScale=0.5f; Note("Game speed 0.5x",Feedback.Success);}
        if(GUILayout.Button("Normal speed") && host) {Time.timeScale=1f; Note("Game speed 1x",Feedback.Success);}
        if(GUILayout.Button("Fast motion") && host) {Time.timeScale=2f; Note("Game speed 2x",Feedback.Success);}
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("+1 key each") && host) KeysForEveryone(board,1);
        if(GUILayout.Button("-1 key each") && host) KeysForEveryone(board,-1);
        GUILayout.EndHorizontal();
        GUI.enabled=wasEnabled;
        if(!host) Reason("Game speed and keys: Host only");
        // While a tile is being picked the button cancels, so leave it clickable.
        string teleportBlocked=hostBlocked ?? (!player ? "Waiting for a turn" : boardAction==1 ? null : BusyReason(player) ?? BoardBusyReason(board));
        if(Act(boardAction==1?"Click a board tile... (click to cancel)":"Teleport current player",teleportBlocked)) ToggleBoardAction(1,"Click a board tile to teleport "+(player?player.GamePlayer.Name:"the current player"));
        string keyBlocked=hostBlocked ?? (!GameManager.KeyController ? "This board has no key controller" : null);
        if(Act(boardAction==2?"Click a board tile... (click to cancel)":"Spawn a key on a tile",keyBlocked)) ToggleBoardAction(2,"Click a board tile to spawn a key");
        GUILayout.Label("Give items and keys to any player from the Items tab.",panelHint);
    }

    BoardPlayer tileRecipient;
    GameBoardController tileBoard;
    void ToggleBoardAction(int action,string prompt) {
        if(boardAction==action) {boardAction=0; Note("Tile selection cancelled"); return;}
        tileBoard=GameManager.Board;
        tileRecipient=action==1 && tileBoard ? tileBoard.CurPlayer : null;
        boardAction=action; panelOpen=false; Note(prompt);
    }

    // Queue ActionHitDice through the board controller. Calling BoardPlayer.HitDice directly leaves the turn stuck.
    void QueueDice(GameBoardController board,BoardPlayer player,int value) {
        string blocked=DiceBlocker(player);
        if(blocked!=null) {Note("Dice not rolled: "+blocked,Feedback.Error); return;}
        int sequence=diceSequence;
        board.QueueAction(new ActionHitDice(player.GamePlayer.GlobalID,(byte)value));
        player.IsRollingDice=false;
        string name=player.GamePlayer.Name;
        Confirm("Dice result "+value+" queued...",
            ()=>diceSequence!=sequence && lastDicePlayer==player && lastDiceValue==value,
            name+" rolled "+value,
            "The game did not apply dice result "+value,6f);
    }

    void KeysForEveryone(GameBoardController board,int amount) {
        var before=new System.Collections.Generic.Dictionary<BoardPlayer,int>();
        var skipped=new System.Collections.Generic.List<string>();
        foreach(var p in board.BoardPlayers) {
            if(!p || (amount<0 && p.Gold<=0)) continue;
            if(BusyReason(p)!=null) {if(p.GamePlayer!=null) skipped.Add(p.GamePlayer.Name); continue;}
            before[p]=p.Gold;
            if(amount>0) p.GiveGold(amount,true); else p.RemoveGold(-amount,false,false);
        }
        string busy=skipped.Count>0 ? " (skipped busy: "+string.Join(", ",skipped.ToArray())+")" : "";
        if(before.Count==0) {Note((skipped.Count>0?"Everyone is busy right now":"Nobody had a key to remove")+busy,Feedback.Error); return;}
        int count=before.Count;
        System.Func<int> confirmed=()=>{
            int ok=0;
            foreach(var pair in before) if(pair.Key && (amount>0 ? pair.Key.Gold>pair.Value : pair.Key.Gold<pair.Value)) ok++;
            return ok;
        };
        Confirm((amount>0?"Giving 1 key to ":"Removing 1 key from ")+count+" player"+(count==1?"":"s")+"...",
            ()=>confirmed()==count,
            (amount>0?"Gave 1 key to ":"Removed 1 key from ")+count+" player"+(count==1?"":"s")+busy,
            "Only some key counts changed. Check the scoreboard",8f);
    }

    int originalFps;
    void ClickBoardTile() {
        var board=GameManager.Board;
        var input=Event.current;
        if(boardAction==0 || panelOpen || input.type!=EventType.MouseDown || input.button!=0 || new Rect(Screen.width-228,54,210,38).Contains(input.mousePosition)) return;
        var view=ScreenCamera();
        if(!board || board!=tileBoard || !ZP.Net.NetSystem.IsServer || !view) {boardAction=0; Note("Tile selection cancelled: board not available",Feedback.Error); return;}
        Vector2 cursor=new Vector2(input.mousePosition.x,Screen.height-input.mousePosition.y);
        BoardNode nearest=null;
        float distance=90*90;
        foreach(var node in board.BoardNodes) {
            if(!node) continue;
            var screen=view.WorldToScreenPoint(node.NodePosition);
            var separation=(cursor-new Vector2(screen.x,screen.y)).sqrMagnitude;
            if(screen.z>0 && separation<distance) {distance=separation;nearest=node;}
        }
        if(!nearest) {Note("Click closer to a board tile",Feedback.Error);return;}
        ApplyBoardTile(board,nearest);
        input.Use();
    }

    void ApplyBoardTile(GameBoardController board,BoardNode target) {
        string unsafeMove=boardAction==1 && tileRecipient ? BusyReason(tileRecipient) ?? BoardBusyReason(board) : null;
        if(unsafeMove!=null) Note("Teleport cancelled: "+unsafeMove+". Try again when they are waiting for input",Feedback.Error);
        else if(boardAction==1 && tileRecipient && board.BoardPlayers.Contains(tileRecipient)) {
            var player=tileRecipient;
            board.DebugMovePlayer(player.GamePlayer.GlobalID,target.NodeID,true);
            Confirm("Teleporting "+player.GamePlayer.Name+"...",()=>player && player.CurrentNode==target,
                player.GamePlayer.Name+" teleported to tile "+target.NodeID,"Teleport to tile "+target.NodeID+" was not applied",4f);
        }
        else if(boardAction==1) Note("Teleport cancelled: selected player left the board",Feedback.Error);
        if(boardAction==2 && GameManager.KeyController) {
            var keys=GameManager.KeyController;
            int before=keys.CurKeyID;
            keys.SpawnKeys(1,target,null);
            Confirm("Spawning a key...",()=>keys && keys.CurKeyID!=before,"Key spawned on tile "+target.NodeID,"No key was spawned",4f);
        }
        boardAction=0;
    }
    static bool horseProtection=true, tankAim=true, winterRoute=true;
    static bool IsLocalHuman(CharacterBase player) {
        return player && player.IsOwner && player.GamePlayer!=null && !player.GamePlayer.IsAI;
    }

    [HarmonyLib.HarmonyPatch(typeof(HorseFighterPlayer),"ApplyDamage")]
    public static class HorseDamage {
        public static bool Prefix(HorseFighterPlayer __instance, ref bool __result) {
            if(!horseProtection || !ZP.Net.NetSystem.IsServer || !IsLocalHuman(__instance)) return true;
            horseBlocked++;
            __result=false;
            return false;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(TanksPlayer),"Fire")]
    public static class TankShot {
        public static void Prefix(TanksPlayer __instance, Vector3 __0, ref Vector3 __1) {
            var game=GameManager.Minigame as TanksController;
            if(!tankAim || !ZP.Net.NetSystem.IsServer || !game || !game.Playable || !IsLocalHuman(__instance) || game.players==null) return;
            float best=float.PositiveInfinity;
            foreach(var player in game.players) {
                if(!player || player==__instance || player.IsDead) continue;
                Vector3 offset=player.MidPoint-__0;
                if(offset.sqrMagnitude>=best || offset.sqrMagnitude<0.01f) continue;
                RaycastHit hit;
                if(Physics.Raycast(__0,offset.normalized,out hit,offset.magnitude,LayerMask.GetMask("Default","Players")) && hit.collider.GetComponentInParent<TanksPlayer>()!=player) continue;
                best=offset.sqrMagnitude;
                __1=offset.normalized;
            }
            if(!float.IsPositiveInfinity(best)) tankAimed++;
        }
    }

    // Live evidence for the support list: what the assists actually did in the current session.
    static int horseBlocked, tankAimed;
    float routeLength;

    static readonly System.Reflection.FieldInfo mazeKeys=HarmonyLib.AccessTools.Field(typeof(WinterMazeController),"mazeKeys");
    static readonly System.Reflection.FieldInfo mazeSurface=HarmonyLib.AccessTools.Field(typeof(WinterMazeController),"navMeshSurface");
    string routeDiagnostic="";
    float nextPath;
    Vector3[] route;
    void DrawWinterRoute() {
        var maze=GameManager.Minigame as WinterMazeController;
        if(!winterRoute || !maze || !maze.Playable) {route=null;nextPath=0;return;}
        if(Event.current.type!=EventType.Repaint) return;
        if(Time.unscaledTime>=nextPath) {
            nextPath=Time.unscaledTime+0.5f;
            route=null;
            var local=maze.players==null ? null : maze.players.Find(IsLocalHuman);
            var keys=mazeKeys==null ? null : mazeKeys.GetValue(maze) as WinterMazeKey[,];
            if(!local || keys==null) {routeDiagnostic=!local?"no local player":"no key grid"; return;}
            // Path with the maze's own navmesh agent type, from points snapped onto the navmesh
            // (keys float above the floor, so their raw positions are not on the mesh).
            var surface=mazeSurface==null ? null : mazeSurface.GetValue(maze) as UnityEngine.AI.NavMeshSurface;
            var filter=new UnityEngine.AI.NavMeshQueryFilter{agentTypeID=surface?surface.agentTypeID:0,areaMask=UnityEngine.AI.NavMesh.AllAreas};
            UnityEngine.AI.NavMeshHit hit;
            if(!UnityEngine.AI.NavMesh.SamplePosition(local.transform.position,out hit,3f,filter)) {routeDiagnostic="player is off the navmesh"; return;}
            Vector3 start=hit.position;
            float best=float.PositiveInfinity;
            int candidates=0, unreachable=0;
            var path=new UnityEngine.AI.NavMeshPath();
            foreach(var key in keys) {
                if(!key || !key.gameObject.activeInHierarchy || !key.IsCollectable) continue;
                candidates++;
                // Keys on top of hedge walls must not snap to the corridor floor beside the wall.
                var keyPosition=key.transform.position;
                if(!UnityEngine.AI.NavMesh.SamplePosition(keyPosition,out hit,2f,filter)
                    || new Vector2(hit.position.x-keyPosition.x,hit.position.z-keyPosition.z).sqrMagnitude>0.8f*0.8f
                    || !UnityEngine.AI.NavMesh.CalculatePath(start,hit.position,filter,path)
                    || path.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete) {unreachable++; continue;}
                var corners=path.corners;
                float length=0;
                for(int i=1;i<corners.Length;i++) length+=Vector3.Distance(corners[i-1],corners[i]);
                if(corners.Length>1 && length>0.3f && length<best) {best=length;route=corners;}
            }
            routeLength=route==null ? 0 : best;
            routeDiagnostic=candidates+" keys, "+unreachable+" unreachable, agent type "+filter.agentTypeID;
        }
        var view=ScreenCamera();
        if(route==null || !view) return;
        for(int i=1;i<route.Length;i++) {
            var a=view.WorldToScreenPoint(route[i-1]+Vector3.up*0.3f);
            var b=view.WorldToScreenPoint(route[i]+Vector3.up*0.3f);
            if(a.z>0 && b.z>0) SchummelPartie.render.Render.DrawLine(new Vector2(a.x,Screen.height-a.y),new Vector2(b.x,Screen.height-b.y),Color.cyan,3f);
        }
    }

    // Minigame cameras are not always tagged MainCamera: fall back to the active camera that renders to the screen.
    static Camera ScreenCamera() {
        var main=Camera.main;
        if(main && main.isActiveAndEnabled) return main;
        Camera best=null;
        foreach(var c in Camera.allCameras)
            if(c.isActiveAndEnabled && c.targetTexture==null && !c.orthographic && (!best || c.depth>best.depth)) best=c;
        return best;
    }

    GUIStyle panelTitle, panelTitleSmall, panelHint, panelToggle, panelButton;

    void PreparePanelStyles() {
        PrepareFeedbackStyles();
        if(panelTitle!=null) return;
        panelTitle=new GUIStyle(GUI.skin.label) {fontSize=23,fontStyle=FontStyle.Bold};
        panelTitle.normal.textColor=new Color(0.75f,0.94f,1f);
        panelTitleSmall=new GUIStyle(GUI.skin.label) {fontSize=15,fontStyle=FontStyle.Bold,wordWrap=true};
        panelTitleSmall.normal.textColor=new Color(0.75f,0.94f,1f);
        panelHint=new GUIStyle(GUI.skin.label) {fontSize=13,wordWrap=true};
        panelHint.normal.textColor=new Color(0.80f,0.87f,0.93f);
        panelToggle=new GUIStyle(GUI.skin.toggle) {fontSize=15,stretchWidth=true,wordWrap=true};
        panelButton=new GUIStyle(GUI.skin.button) {fontSize=15,fontStyle=FontStyle.Bold,fixedHeight=36};
    }

    static readonly string[] Tabs={"Board","Items","Minigame","Practice","Cosmetics","Settings"};

    void DrawMinigame() {
        var game=GameManager.Minigame;
        bool host=ZP.Net.NetSystem.IsServer;
        GUILayout.Label(game ? "Active minigame: "+(GameManager.CurrentMinigameDef?MinigameName(GameManager.CurrentMinigameDef):game.GetType().Name) : "No minigame running. Switches below apply when one starts.",panelHint);
        string endBlocked=!game ? "No minigame running" : !host ? "Host only" : !game.Playable ? "Wait for the round to start" : null;
        if(Act("End minigame",endBlocked)) {
            var round=game;
            round.EndRound(1f,1f,true);
            Confirm("Ending the minigame...",()=>!round || !round.Playable,"Minigame ended","The minigame did not end",6f);
        }
        if(game is HorseFighterController) {
            horseProtection=GUILayout.Toggle(horseProtection,"God Mode (local player)",panelToggle);
            if(!host) Reason("God Mode works only when you host");
            else GUILayout.Label("Hits blocked this session: "+horseBlocked,panelHint);
        }
        if(game is TanksController) {
            tankAim=GUILayout.Toggle(tankAim,"Aim shots at visible opponents",panelToggle);
            if(!host) Reason("Aim assist works only when you host");
            else GUILayout.Label("Shots aimed this session: "+tankAimed,panelHint);
        }
        if(game is WinterMazeController) {
            winterRoute=GUILayout.Toggle(winterRoute,"Show route to nearest reachable key",panelToggle);
            GUILayout.Label(route!=null ? "Route shown: "+routeLength.ToString("0")+" m to the nearest key" : "No reachable key found yet ("+routeDiagnostic+")",panelHint);
        }
        foreach(var module in ModuleManager.Modules) {
            if(module is ModuleGUI || module is ModuleDebug) continue;
            if(module is Minigame && (!game || !module.GetType().BaseType.GetGenericArguments()[0].IsInstanceOfType(game))) continue;
            GUILayout.Space(4);
            // Decide the sub-switches from the state before this click, so every GUI event of a frame
            // draws the same controls; the click shows up on the next frame.
            bool wasEnabled=module.Enabled;
            if(GUILayout.Toggle(wasEnabled,module.Name,panelToggle)!=wasEnabled) module.Toggle();
            if(module is ModuleSpeed) Reason("Speed override changes movement for every minigame and can feel slippery.");
            if(wasEnabled) foreach(var setting in SchummelPartie.setting.SettingManager.Get(module.Name)) {
                var toggle=setting as SchummelPartie.setting.settings.SettingSwitch;
                if(toggle==null || setting.Name=="Enabled") continue;
                bool active=(bool)setting.GetValue();
                bool next=GUILayout.Toggle(active,"    "+setting.Name,panelToggle);
                if(next==active) continue;
                setting.SetValue(next);
                // Keep the original SchummelPartie window's tick in step.
                if(toggle.toggle!=null) toggle.toggle.Value=next;
            }
        }
        if(GUILayout.Button("Show / hide detailed minigame settings") && ModuleGUI.Instance!=null) ModuleGUI.Instance.Toggle();
        GUILayout.Space(10);
        DrawSupportList();
    }

    void DrawPanel() {
        PreparePanelStyles();
        if(GUI.Button(new Rect(Screen.width-228,54,210,38), panelOpen ? "Close Mod Controls" : "Open Mod Controls",panelButton)) panelOpen=!panelOpen;
        if(!panelOpen) {
            if(CursorCapturedByGame) GUI.Label(new Rect(Screen.width-228,94,210,24),"Press Esc to free the mouse",panelHint);
            return;
        }
        var bounds=new Rect(Screen.width-502,99,484,Mathf.Min(700,Screen.height-108));
        Color originalColor=GUI.color;
        GUI.color=new Color(0.055f,0.085f,0.125f,0.97f);
        GUI.DrawTexture(bounds,Texture2D.whiteTexture);
        GUI.color=new Color(0.31f,0.78f,0.89f);
        GUI.DrawTexture(new Rect(bounds.x,bounds.y,bounds.width,3),Texture2D.whiteTexture);
        GUI.color=originalColor;
        GUILayout.BeginArea(new Rect(bounds.x+14,bounds.y+12,bounds.width-28,bounds.height-24));
        GUILayout.BeginHorizontal();
        GUILayout.Label("SchummelPartie",panelTitle);
        GUILayout.FlexibleSpace();
        if(state!=null) GUILayout.Label("Preset: "+(string.IsNullOrEmpty(state.SelectedPreset)?"none":state.SelectedPreset),panelHint);
        GUILayout.EndHorizontal();
        int nextTab=GUILayout.SelectionGrid(tab,Tabs,3,GUILayout.Height(60));
        if(nextTab!=tab) {tab=nextTab;scroll=Vector2.zero;}
        DrawStatusLine();
        if(CursorReleasedForMenu) GUILayout.Label("Mouse freed for this menu. Close Mod Controls to aim and look around again.",panelHint);
        GUILayout.Space(6);
        scroll=GUILayout.BeginScrollView(scroll);
        switch(tab) {
            case 0: DrawBoard(); break;
            case 1: DrawItems(); break;
            case 2: DrawMinigame(); break;
            case 3: DrawPractice(); break;
            case 4:
                GUILayout.Label("Unlock cosmetics for your local loadout.",panelHint);
                if(Act("Unlock all local cosmetics",UnlocksManager.Instance?null:"Wait for your profile to load")) UnlockCosmetics();
                break;
            default: DrawSettings(); break;
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
    public override void OnGUI() {
        DrawWinterRoute();
        PreparePanelStyles();
        if(setupOpen && state!=null) {DrawSetup(); return;}
        DrawPanel();
        ClickBoardTile();
        if(cam || (!panelOpen && Time.unscaledTime<until)) {
            Color old=GUI.contentColor;
            if(!cam) GUI.contentColor=statusKind==Feedback.Success ? SuccessColor : statusKind==Feedback.Error ? ErrorColor : InfoColor;
            GUI.Box(new Rect(10,10,520,30),cam?"FREE CAM | WASD move | arrows look | Q/E height | Ctrl+F8 exit":status);
            GUI.contentColor=old;
        }
    }
}
