using UnityEngine;
using UnityEngine.Rendering;

/// Las cuatro cámaras de los pasillos. Solo dibujan mientras alguien mira el monitor en este equipo.
public class SecurityCams : MonoBehaviour
{
    public static SecurityCams I { get; private set; }
    public Camera[] cams; public Renderer[] lamps;
    public bool Watching { get; private set; }
    RenderTexture[] screens; bool fog;

    void Awake() { I = this; foreach (Camera c in cams) c.enabled = false; }
    void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; }
    void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; }
    void OnDestroy() { Stop(); if (I == this) I = null; }

    // La oscuridad depende de la vista del jugador; las cámaras ven el pasillo con su propia luz.
    void Before(ScriptableRenderContext _, Camera c) { if (!Mine(c)) return; fog = RenderSettings.fog; RenderSettings.fog = false; }
    void After(ScriptableRenderContext _, Camera c) { if (Mine(c)) RenderSettings.fog = fog; }
    bool Mine(Camera c) => System.Array.IndexOf(cams, c) >= 0;

    public RenderTexture[] Watch()
    {
        Stop(); Watching = true; screens = new RenderTexture[cams.Length];
        for (int i = 0; i < cams.Length; i++) cams[i].targetTexture = screens[i] = new RenderTexture(512, 288, 24);
        return screens;
    }

    public void Stop()
    {
        Watching = false; if (screens == null) return;
        for (int i = 0; i < cams.Length; i++) { if (cams[i] != null) { cams[i].enabled = false; cams[i].targetTexture = null; } screens[i].Release(); Destroy(screens[i]); }
        screens = null;
    }

    void Update()
    {
        Session s = Session.I; bool signal = s.sabotage != Sabotage.Comms;
        // Una cámara por cuadro, para que el juego siga fluido.
        for (int i = 0; i < cams.Length; i++) cams[i].enabled = Watching && signal && Time.frameCount % cams.Length == i;

        bool seen = Watching; foreach (Session.Player p in s.players.Values) if (p.connected && (p.flags & MoveFlags.Watching) != 0) seen = true;
        Color c = seen && signal && s.phase == Phase.Playing && Time.time % 0.8f < 0.4f ? new Color(1, 0.1f, 0.1f) : new Color(0.12f, 0.03f, 0.03f);
        var b = new MaterialPropertyBlock(); b.SetColor("_BaseColor", c); foreach (Renderer r in lamps) r.SetPropertyBlock(b);
    }
}
