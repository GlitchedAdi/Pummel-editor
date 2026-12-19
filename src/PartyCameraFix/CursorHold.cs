using UnityEngine;

// Mouse-driven minigames (Barn Brawl, Daring Dogfight, Sidestep Slope, Treasure Hunt and others) set
// GameManager.CaptureInput, and GameManager.Update then re-locks and hides the cursor every frame, so
// clicks land in the middle of the screen instead of on the menu. While Mod Controls or setup is open,
// hold the game's capture off, remember what the game asks for meanwhile, and hand it back on close.
public partial class PartyCameraFix {
    static bool holdingCursor, gameWantsCapture;

    void UpdateCursorHold() {
        bool menuOpen=panelOpen || (setupOpen && state!=null);
        if(menuOpen && !holdingCursor) {
            gameWantsCapture=GameManager.CaptureInput;
            if(gameWantsCapture) GameManager.CaptureInput=false;
            holdingCursor=true;
        } else if(!menuOpen && holdingCursor) {
            holdingCursor=false;
            if(gameWantsCapture) GameManager.CaptureInput=true;
        }
        if(holdingCursor && gameWantsCapture) {
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }
    }

    // True while the menu is holding a minigame's mouse capture.
    static bool CursorReleasedForMenu {get {return holdingCursor && gameWantsCapture;}}

    // True when the game has the mouse locked, so the closed menu's button cannot be clicked.
    static bool CursorCapturedByGame {get {return !holdingCursor && Cursor.lockState==CursorLockMode.Locked;}}

    [HarmonyLib.HarmonyPatch(typeof(GameManager),"CaptureInput",HarmonyLib.MethodType.Setter)]
    public static class CaptureHold {
        public static bool Prefix(bool value) {
            if(!holdingCursor) return true;
            gameWantsCapture=value;
            return false;
        }
    }
}
