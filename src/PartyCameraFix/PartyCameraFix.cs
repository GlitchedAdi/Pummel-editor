using UnityEngine;
using MelonLoader;
using SchummelPartie.module;
using SchummelPartie.module.modules;
[assembly: MelonInfo(typeof(PartyCameraFix), "Party Camera Fix", "1.0.0", "Local")]
[assembly: MelonGame("Rebuilt Games", "Pummel Party")]
public class PartyCameraFix : MelonMod {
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
    void Note(string s) {
        status=s; until=Time.unscaledTime+4;
        LoggerInstance.Msg(s);
    }
    public override void OnUpdate() {
        Restore();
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
            if(!cam) { Note("No gameplay camera found"); return; }
            pos=cam.transform.position; rot=cam.transform.rotation;
            Note("Free camera on: "+cam.name);
        }
        if(!cam) return;
        if(!cam.isActiveAndEnabled) { cam=null; return; }
        float dt=Mathf.Min(Time.unscaledDeltaTime,0.05f);
        rot=Quaternion.AngleAxis(Axis(KeyCode.RightArrow,KeyCode.LeftArrow)*90*dt,Vector3.up)*rot*Quaternion.AngleAxis(Axis(KeyCode.DownArrow,KeyCode.UpArrow)*90*dt,Vector3.right);
        pos+= (rot*new Vector3(Axis(KeyCode.D,KeyCode.A),0,Axis(KeyCode.W,KeyCode.S))+Vector3.up*Axis(KeyCode.E,KeyCode.Q))*dt*(Input.GetKey(KeyCode.LeftShift)?30:8);
    }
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
        Note("Unlocked "+count+" local cosmetics");
    }
    int boardAction;
    BoardPlayer recipient;
    bool quietItems=true;
    string itemSearch="";
    void DrawBoard() {
        if(GUILayout.Button("Toggle free camera")) cameraButton=true;
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("15 FPS")) Application.targetFrameRate=15;
        if(GUILayout.Button("Restore FPS")) Application.targetFrameRate=originalFps;
        GUILayout.EndHorizontal();
        var board=GameManager.Board;
        if(!board || !board.IsInitialized) {
            boardAction=0;
            recipient=null;
            GUILayout.Label("Start a board match to use these controls.");
            return;
        }
        var player=board.CurPlayer;
        GUILayout.Label("Choose dice result");
        GUI.enabled=player && player.IsRollingDice && player.IsOwner && !player.GamePlayer.IsAI;
        for(int row=0;row<2;row++) {
            GUILayout.BeginHorizontal();
            for(int col=1;col<=5;col++) {
                int value=row*5+col;
                if(GUILayout.Button(value.ToString())) {board.QueueAction(new ActionHitDice(player.GamePlayer.GlobalID,(byte)value)); player.IsRollingDice=false; Note("Queued dice result "+value);}
            }
            GUILayout.EndHorizontal();
        }
        GUI.enabled=true;
        if(!ZP.Net.NetSystem.IsServer) { GUILayout.Label("Items, keys and teleport require hosting."); return; }
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("Slow motion")) Time.timeScale=0.5f;
        if(GUILayout.Button("Normal speed")) Time.timeScale=1f;
        if(GUILayout.Button("Fast motion")) Time.timeScale=2f;
        GUILayout.EndHorizontal();
        GUILayout.Label(player ? "Current turn: "+player.GamePlayer.Name : "Waiting for a turn");
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("+1 key each")) foreach(var p in board.BoardPlayers) if(p) p.GiveGold(1,true);
        if(GUILayout.Button("-1 key each")) foreach(var p in board.BoardPlayers) if(p && p.Gold>0) p.RemoveGold(1,false,false);
        GUILayout.EndHorizontal();
        GUILayout.Label("Choose a recipient for keys and items");
        foreach(var candidate in board.BoardPlayers) {
            if(candidate && GUILayout.Toggle(recipient==candidate,candidate.GamePlayer.Name,"Button"))
                recipient=candidate;
        }
        if(recipient && !System.Linq.Enumerable.Contains(board.BoardPlayers,recipient)) recipient=null;
        GUILayout.Label(recipient ? "Giving to "+recipient.GamePlayer.Name : "Select a player above");
        quietItems=GUILayout.Toggle(quietItems,"Hide item pickup animation");
        if(recipient && GUILayout.Button("Give selected player 1 key")) recipient.GiveGold(1,true);
        if(recipient && GUILayout.Button("Give selected player 5 keys + random item")) {
            recipient.GiveGold(5,true);
            var item=GameManager.ItemList.GetRandomItem(recipient,false);
            if(item!=null) recipient.GiveItem(item.itemIndex,!quietItems,Vector3.zero);
        }
        if(player && GUILayout.Button("Teleport current player")) {boardAction=1; panelOpen=false; Note("Click a board tile to teleport the current player");}
        if(GUILayout.Button("Spawn a key on a tile")) {boardAction=2; panelOpen=false; Note("Click a board tile to spawn a key");}
        GUILayout.Label("Search items to give to the selected player");
        itemSearch=GUILayout.TextField(itemSearch);
        var list=GameManager.ItemList;
        if(recipient && list!=null)
            foreach(var item in list.items) {
                if(item==null || !list.IsItemActive(item.itemIndex)) continue;
                string name=System.Text.RegularExpressions.Regex.Replace(item.enumReference.ToString(),"([a-z])([A-Z])","$1 $2");
                if(name.IndexOf(itemSearch,System.StringComparison.OrdinalIgnoreCase)<0 && (item.itemNameToken??"").IndexOf(itemSearch,System.StringComparison.OrdinalIgnoreCase)<0) continue;
                if(GUILayout.Button(name)) Note(recipient.GiveItem(item.itemIndex,!quietItems,Vector3.zero) ? "Added "+name+" to "+recipient.GamePlayer.Name : "Could not add "+name);
            }
    }
    int originalFps;
    void ClickBoardTile() {
        var board=GameManager.Board;
        var input=Event.current;
        if(boardAction==0 || panelOpen || input.type!=EventType.MouseDown || input.button!=0 || new Rect(Screen.width-228,54,210,38).Contains(input.mousePosition)) return;
        if(!board || !ZP.Net.NetSystem.IsServer || !Camera.main) {boardAction=0;return;}
        Vector2 cursor=new Vector2(input.mousePosition.x,Screen.height-input.mousePosition.y);
        BoardNode nearest=null;
        float distance=90*90;
        foreach(var node in board.BoardNodes) {
            if(!node) continue;
            var screen=Camera.main.WorldToScreenPoint(node.NodePosition);
            var separation=(cursor-new Vector2(screen.x,screen.y)).sqrMagnitude;
            if(screen.z>0 && separation<distance) {distance=separation;nearest=node;}
        }
        if(!nearest) {Note("Click closer to a board tile");return;}
        if(boardAction==1 && board.CurPlayer) {
            board.DebugMovePlayer(board.CurPlayer.GamePlayer.GlobalID,nearest.NodeID,true);
            Note("Teleport requested for "+board.CurPlayer.GamePlayer.Name);
        }
        if(boardAction==2 && GameManager.KeyController) {GameManager.KeyController.SpawnKeys(1,nearest,null);Note("Spawned one key");}
        boardAction=0;
        input.Use();
    }
    static bool horseProtection=true, tankAim=true, winterRoute=true;
    static bool IsLocalHuman(CharacterBase player) {
        return player && player.IsOwner && player.GamePlayer!=null && !player.GamePlayer.IsAI;
    }

    [HarmonyLib.HarmonyPatch(typeof(HorseFighterPlayer),"ApplyDamage")]
    public static class HorseDamage {
        public static bool Prefix(HorseFighterPlayer __instance, ref bool __result) {
            if(!horseProtection || !ZP.Net.NetSystem.IsServer || !IsLocalHuman(__instance)) return true;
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
        }
    }

    static readonly System.Reflection.FieldInfo mazeKeys=HarmonyLib.AccessTools.Field(typeof(WinterMazeController),"mazeKeys");
    float nextPath;
    Vector3[] route;
    void DrawWinterRoute() {
        var maze=GameManager.Minigame as WinterMazeController;
        if(!winterRoute || !maze || !maze.Playable) {route=null;nextPath=0;return;}
        if(Event.current.type!=EventType.Repaint || !Camera.main) return;
        if(Time.unscaledTime>=nextPath) {
            nextPath=Time.unscaledTime+0.5f;
            route=null;
            var local=maze.players==null ? null : maze.players.Find(IsLocalHuman);
            var keys=mazeKeys==null ? null : mazeKeys.GetValue(maze) as WinterMazeKey[,];
            if(!local || keys==null) return;
            float best=float.PositiveInfinity;
            var path=new UnityEngine.AI.NavMeshPath();
            foreach(var key in keys) {
                if(!key || !key.gameObject.activeInHierarchy || !UnityEngine.AI.NavMesh.CalculatePath(local.transform.position,key.transform.position,UnityEngine.AI.NavMesh.AllAreas,path) || path.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                var corners=path.corners;
                float length=0;
                for(int i=1;i<corners.Length;i++) length+=Vector3.Distance(corners[i-1],corners[i]);
                if(corners.Length>1 && length<best) {best=length;route=corners;}
            }
        }
        if(route==null) return;
        for(int i=1;i<route.Length;i++) {
            var a=Camera.main.WorldToScreenPoint(route[i-1]);
            var b=Camera.main.WorldToScreenPoint(route[i]);
            if(a.z>0 && b.z>0) SchummelPartie.render.Render.DrawLine(new Vector2(a.x,Screen.height-a.y),new Vector2(b.x,Screen.height-b.y),Color.cyan,3f);
        }
    }

    GUIStyle panelTitle, panelHint, panelToggle, panelButton;

    void PreparePanelStyles() {
        if(panelTitle!=null) return;
        panelTitle=new GUIStyle(GUI.skin.label) {fontSize=23,fontStyle=FontStyle.Bold};
        panelTitle.normal.textColor=new Color(0.75f,0.94f,1f);
        panelHint=new GUIStyle(GUI.skin.label) {fontSize=13,wordWrap=true};
        panelHint.normal.textColor=new Color(0.80f,0.87f,0.93f);
        panelToggle=new GUIStyle(GUI.skin.toggle) {fontSize=15,stretchWidth=true};
        panelButton=new GUIStyle(GUI.skin.button) {fontSize=15,fontStyle=FontStyle.Bold,fixedHeight=36};
    }

    void DrawPanel() {
        PreparePanelStyles();
        if(GUI.Button(new Rect(Screen.width-228,54,210,38), panelOpen ? "Close Mod Controls" : "Open Mod Controls",panelButton)) panelOpen=!panelOpen;
        if(!panelOpen) return;
        var bounds=new Rect(Screen.width-452,99,434,Mathf.Min(610,Screen.height-108));
        Color originalColor=GUI.color;
        GUI.color=new Color(0.055f,0.085f,0.125f,0.97f);
        GUI.DrawTexture(bounds,Texture2D.whiteTexture);
        GUI.color=new Color(0.31f,0.78f,0.89f);
        GUI.DrawTexture(new Rect(bounds.x,bounds.y,bounds.width,3),Texture2D.whiteTexture);
        GUI.color=originalColor;
        GUILayout.BeginArea(new Rect(bounds.x+14,bounds.y+12,bounds.width-28,bounds.height-24));
        GUILayout.Label("SchummelPartie",panelTitle);
        int nextTab=GUILayout.Toolbar(tab,new[]{"Board","Minigame","Cosmetics"},GUILayout.Height(32));
        if(nextTab!=tab) {tab=nextTab;scroll=Vector2.zero;}
        GUILayout.Space(10);
        scroll=GUILayout.BeginScrollView(scroll);
        if(tab==0) {
            DrawBoard();
            if(GUILayout.Button("Open / close original settings") && ModuleGUI.Instance!=null) ModuleGUI.Instance.Toggle();
        } else if(tab==1) {
            var game=GameManager.Minigame;
            GUILayout.Label(game ? "Active minigame controls" : "Start a minigame to see its controls.",panelHint);
            if(game is HorseFighterController || game is TanksController || game is WinterMazeController) GUILayout.Label("These assists start enabled. Use the switch to turn one off.",panelHint);
            if(game && game.Playable && ZP.Net.NetSystem.IsServer && GUILayout.Button("End minigame")) game.EndRound(1f,1f,true);
            if(game is HorseFighterController && ZP.Net.NetSystem.IsServer) horseProtection=GUILayout.Toggle(horseProtection,"God Mode (local player)",panelToggle);
            if(game is TanksController && ZP.Net.NetSystem.IsServer) tankAim=GUILayout.Toggle(tankAim,"Aim shots at visible opponents",panelToggle);
            if(game is WinterMazeController) winterRoute=GUILayout.Toggle(winterRoute,"Show route to nearest reachable key",panelToggle);
            foreach(var module in ModuleManager.Modules) {
                if(module is ModuleGUI || module is ModuleDebug) continue;
                if(module is Minigame && (!game || !module.GetType().BaseType.GetGenericArguments()[0].IsInstanceOfType(game))) continue;
                GUILayout.Space(4);
                bool enabled=GUILayout.Toggle(module.Enabled,module.Name,panelToggle);
                if(enabled!=module.Enabled) module.Toggle();
                if(enabled) foreach(var setting in SchummelPartie.setting.SettingManager.Get(module.Name)) {
                    if(!(setting is SchummelPartie.setting.settings.SettingSwitch) || setting.Name=="Enabled") continue;
                    bool active=(bool)setting.GetValue();
                    bool next=GUILayout.Toggle(active,"    "+setting.Name);
                    if(next!=active) setting.SetValue(next);
                }
            }
            if(GUILayout.Button("Show / hide detailed minigame settings") && ModuleGUI.Instance!=null) ModuleGUI.Instance.Toggle();
        } else {
            GUILayout.Label("Unlock cosmetics for your local loadout.");
            if(UnlocksManager.Instance && GUILayout.Button("Unlock all local cosmetics")) UnlockCosmetics();
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
    public override void OnGUI() {
        DrawWinterRoute();
        DrawPanel();
        ClickBoardTile();
        if(cam || Time.unscaledTime<until)
            GUI.Box(new Rect(10,10,460,30),cam?"FREE CAM | WASD move | arrows look | Q/E height | Ctrl+F8 exit":status);
    }
}
