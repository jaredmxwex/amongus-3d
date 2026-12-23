using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Efectos de sonido: los de Assets/Resources/Sonidos y, si alguno no está ahí, uno propio generado por código.
/// Para cambiar uno, pon un audio con su mismo nombre en esa carpeta (por ejemplo, matar.wav).
public class Sfx : MonoBehaviour
{
    public static Sfx I { get; private set; }
    public static float Volume { get => PlayerPrefs.GetFloat("sfx_volumen", 0.7f); set => PlayerPrefs.SetFloat("sfx_volumen", value); }

    const int Rate = 44100;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    AudioSource flat, siren;
    Phase phase; Sabotage sabotage; int vent = -1, voted, count; bool room; Vector3 lastMe; float stepMe; float alert;
    readonly Dictionary<int, (Vector3 pos, float step, bool vent)> others = new Dictionary<int, (Vector3, float, bool)>();

    void Awake()
    {
        I = this; flat = gameObject.AddComponent<AudioSource>(); flat.playOnAwake = false;
        siren = gameObject.AddComponent<AudioSource>(); siren.playOnAwake = false; siren.loop = true;
        foreach (string n in Names) Get(n); // se preparan al empezar para que no haya tirones
    }
    void OnDestroy() { if (I == this) I = null; }
    void Start() { Session.I.KilledEvent += OnKilled; Session.I.ProtectedEvent += OnProtected; }

    public static void Play(string name, float volume = 1) { if (I != null) I.flat.PlayOneShot(Get(name), volume * Volume); }

    public static void At(string name, Vector3 where, float range = 14, float volume = 1)
    {
        if (I == null || Camera.main == null || Vector3.Distance(Camera.main.transform.position, where) > range) return;
        var g = new GameObject("Sonido " + name); g.transform.position = where; var a = g.AddComponent<AudioSource>(); a.clip = Get(name); a.volume = volume * Volume;
        a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 1; a.maxDistance = range; a.dopplerLevel = 0; a.Play(); Destroy(g, a.clip.length + 0.1f);
    }

    void OnKilled(int victim, int killer, int how) { if (killer == Session.I.myId) Play("matar"); } // a la víctima le suena su animación
    public const int StepSounds = 14; static int lastStep;
    /// Pasos metálicos de la nave, sin repetir el mismo dos veces seguidas.
    static string Step() { lastStep = (lastStep + UnityEngine.Random.Range(1, StepSounds)) % StepSounds; return "paso_" + (lastStep + 1); }
    void OnProtected(int id) { if (id == Session.I.myId || Session.I.Impostor) Play("escudo"); }

    void Update()
    {
        Session s = Session.I;
        int n = s.players.Values.Count(p => p.connected);
        if (s.InRoom != room) { room = s.InRoom; count = n; if (room) Play("entrar"); }
        if (room && s.phase == Phase.Lobby && n != count) Play(n > count ? "entrar" : "salir", 0.8f);
        count = n;

        if (s.phase != phase)
        {
            Phase before = phase; phase = s.phase;
            if (phase == Phase.Reveal) Play("papel");
            else if (phase == Phase.Playing && before == Phase.Reveal) Play("inicio", 0.6f);
            else if (phase == Phase.Meeting) Play(s.meetingBody == 255 ? "emergencia" : "reporte");
            else if (phase == Phase.Eject) Play("expulsion");
            else if (phase == Phase.End) StartCoroutine(Ending());
        }
        int v = phase == Phase.Meeting ? s.players.Values.Count(p => p.voted) : 0; if (v > voted) Play("voto"); voted = v;
        if (s.alertUntil > alert) { alert = s.alertUntil; At("alboroto", s.alertPos, 200); }
        if (s.vent != vent) { vent = s.vent; if (phase == Phase.Playing) Play("ventilacion"); }

        if (s.sabotage != sabotage)
        {
            bool critical = s.sabotage == Sabotage.Reactor || s.sabotage == Sabotage.Oxygen;
            if (s.sabotage != Sabotage.None) { if (!critical) Play(s.sabotage == Sabotage.Lights ? "luces" : "interferencia"); } else if (phase == Phase.Playing) Play("arreglado");
            sabotage = s.sabotage;
            if (critical) { siren.clip = Get("alarma"); siren.Play(); } else siren.Stop();
        }
        if (siren.isPlaying) { siren.volume = Volume * 0.45f; if (phase != Phase.Playing) siren.Stop(); }
        Steps(s);
    }

    // Quién ganó llega justo después del cambio de fase.
    System.Collections.IEnumerator Ending() { yield return new WaitForSecondsRealtime(0.15f); Session s = Session.I; Play(s.impostorsWon ? "victoria_impostor" : s.Impostor ? "derrota" : "victoria"); }

    void Steps(Session s)
    {
        bool walking = phase == Phase.Playing || phase == Phase.Lobby; if (!walking || !room) { others.Clear(); return; }
        if (FirstPerson.I != null)
        {
            Vector3 p = FirstPerson.I.transform.position; float d = Flat(p - lastMe); lastMe = p;
            if (d < 1.5f && s.vent < 0 && s.Alive) { stepMe += d; if (stepMe > 1.6f) { stepMe = 0; Play(Step(), 0.5f); } }
        }
        if (GameWorld.I == null) return;
        foreach (var a in GameWorld.I.avatars)
        {
            if (!s.players.TryGetValue(a.Key, out Session.Player q)) continue;
            Vector3 p = a.Value.transform.position; bool hidden = (q.flags & MoveFlags.InVent) != 0, unseen = (q.flags & MoveFlags.Hidden) != 0;
            if (!others.TryGetValue(a.Key, out var o)) { others[a.Key] = (p, 0, hidden); continue; }
            float d = Flat(p - o.pos), step = o.step + (d < 1.5f ? d : 0);
            if (hidden != o.vent && q.alive) At("ventilacion", p, 9);
            if (step > 1.6f) { step = 0; if (q.alive && !hidden && !unseen) At(Step(), p, 9, 0.8f); }
            others[a.Key] = (p, step, hidden);
        }
    }
    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

    // ------------------------------------------------------------ síntesis
    public static IEnumerable<string> Names => Recipes.Keys.Concat(Files);
    static readonly string[] Files = new[] { "papel", "inicio", "alarma", "reporte", "emergencia", "matar", "muerte_1", "muerte_2", "muerte_3", "muerte_4", "tarea", "cerrar", "ventilacion", "seleccion", "voto", "tecla", "victoria_impostor" }.Concat(Enumerable.Range(1, StepSounds).Select(i => "paso_" + i)).ToArray();
    public static AudioClip Get(string name)
    {
        if (clips.TryGetValue(name, out AudioClip c) && c != null) return c;
        c = Resources.Load<AudioClip>("Sonidos/" + name);
        if (c == null)
        {
            if (!Recipes.ContainsKey(name)) { Debug.LogWarning("Falta el sonido " + name); return clips[name] = AudioClip.Create(name, 100, 1, Rate, false); }
            var (seconds, f) = Recipes[name]; int n = (int)(seconds * Rate); var d = new float[n]; noise = 22222; low = 0; float peak = 0.001f;
            for (int i = 0; i < n; i++) { d[i] = f(i / (float)Rate); peak = Mathf.Max(peak, Mathf.Abs(d[i])); }
            int fade = Mathf.Min(n / 4, 400);
            for (int i = 0; i < n; i++) d[i] *= 0.8f / peak * (i > n - fade ? (n - i) / (float)fade : 1);
            c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(d, 0);
        }
        return clips[name] = c;
    }

    static uint noise; static float low;
    static float Noise() { noise ^= noise << 13; noise ^= noise >> 17; noise ^= noise << 5; return noise / (float)uint.MaxValue * 2 - 1; }
    static float Soft(float amount) => low += (Noise() - low) * amount;                            // ruido grave
    static float Sin(float hz, float t) => Mathf.Sin(t * hz * 2 * Mathf.PI);
    static float Sweep(float from, float to, float t, float length) => Mathf.Sin(2 * Mathf.PI * (from * t + (to - from) * t * t / (2 * length)));
    static float Buzz(float hz, float t) => Sin(hz, t) + Sin(hz * 2, t) * 0.5f + Sin(hz * 3, t) * 0.33f + Sin(hz * 5, t) * 0.2f;
    static float Fall(float t, float speed) => t < 0 ? 0 : Mathf.Min(1, t * 300) * Mathf.Exp(-t * speed);
    static float Tune(float t, float gap, float decay, params float[] hz)
    {
        float s = 0; for (int i = 0; i < hz.Length; i++) { float u = t - i * gap; if (u > 0) s += (Sin(hz[i], u) + Sin(hz[i] * 2, u) * 0.3f) * Fall(u, decay); } return s;
    }

    static readonly Dictionary<string, (float, Func<float, float>)> Recipes = new Dictionary<string, (float, Func<float, float>)>
    {
        ["fanfarria"] = (1.5f, t => Tune(t, 0.09f, 3, 392, 523, 659, 784) + Tune(t - 0.36f, 0, 2.2f, 523, 659, 1047) * 0.8f),
        ["clic"] = (0.06f, t => Sin(920, t) * Fall(t, 70)),
        ["luces"] = (0.9f, t => Sweep(300, 30, t, 0.9f) * Fall(t, 3) + Noise() * 0.4f * Fall(t, 25)),
        ["interferencia"] = (0.9f, t => Noise() * 0.5f * (Sin(13, t) > 0 ? 1 : 0.15f) * Fall(t, 2) + Sin(1400 + 500 * Sin(9, t), t) * 0.2f * Fall(t, 3)),
        ["arreglado"] = (0.8f, t => Tune(t, 0.12f, 6, 440, 659)),
        ["puerta"] = (0.55f, t => Soft(0.3f) * 1.5f * Mathf.Min(1, t * 8) * (t < 0.32f ? 1 : 0) + (Sin(75, t) * 1.5f + Noise() * 0.4f) * Fall(t - 0.32f, 15)),
        ["expulsion"] = (2.2f, t => Soft(0.06f) * 3 * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.2f)) + Sweep(420, 70, t, 2.2f) * 0.35f * Fall(t, 1.3f)),
        ["victoria"] = (2.4f, t => Tune(t, 0.16f, 2.2f, 392, 494, 587, 784, 988)),
        ["derrota"] = (2.4f, t => Tune(t, 0.34f, 2, 330, 294, 247, 185)),
        ["escudo"] = (0.8f, t => Sweep(500, 1500, t, 0.8f) * 0.5f * Fall(t, 4) + Tune(t, 0.08f, 6, 1047, 1319) * 0.5f),
        ["entrar"] = (0.4f, t => Tune(t, 0.09f, 12, 494, 740)),
        ["salir"] = (0.4f, t => Tune(t, 0.09f, 12, 740, 494)),
        ["alboroto"] = (2.4f, t => Buzz(t % 0.4f < 0.2f ? 880 : 660, t) * Mathf.Min(1, (2.4f - t) * 4)),
        ["desaparecer"] = (0.7f, t => Sweep(900, 180, t, 0.7f) * Fall(t, 4) + Noise() * 0.25f * Fall(t, 8)),
        ["pista"] = (0.5f, t => Tune(t, 0.1f, 9, 523, 784)),
        ["chispa"] = (0.18f, t => Noise() * Fall(t, 28) + Sin(2400, t) * 0.4f * Fall(t, 40)),
        ["interruptor"] = (0.1f, t => Noise() * 0.6f * Fall(t, 70) + Sin(240, t) * Fall(t, 50)),
        ["basura"] = (1.1f, t => Soft(0.35f) * 2 * Fall(t, 2.5f) * (0.4f + 0.6f * Mathf.Abs(Sin(7.3f, t) * Sin(4.1f, t))) + Sin(210, t) * 0.3f * Fall(t - 0.2f, 14) + Sin(160, t) * 0.4f * Fall(t - 0.45f, 14)),
        ["laser"] = (0.2f, t => Sweep(1900, 260, t, 0.2f) * Fall(t, 14)),
        ["explosion"] = (0.5f, t => Soft(0.25f) * 2.4f * Fall(t, 9) + Sweep(140, 40, t, 0.5f) * Fall(t, 8)),
        ["error"] = (0.35f, t => Buzz(150, t) * 0.6f * Mathf.Min(1, (0.35f - t) * 12)),
        ["camara"] = (0.2f, t => Noise() * 0.5f * Fall(t, 30) + Sin(1800, t) * 0.3f * Fall(t, 25)),
    };
}
