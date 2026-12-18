namespace SchummelPartie.module.modules;

public class ModuleDebug : Module
{
    public ModuleDebug() : base("Debug", "Toggle the Debug mode.")
    {
    }

    public override void OnUpdate()
    {
        var game = GameManager.Minigame;
        if (!Enabled || game == null || !game.Playable || !ZP.Net.NetSystem.IsServer)
            return;
        bool shiftHeld = UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftShift)
            || UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightShift);
        if (shiftHeld && UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.E))
        {
            game.EndRound(1f, 1f, true);
            MelonLoader.MelonLogger.Msg("Host requested minigame end.");
        }
    }

    protected override void OnEnable()
    {
        GameManager.DEBUGGING = true;
    }

    protected override void OnDisable()
    {
        GameManager.DEBUGGING = false;
    }
}