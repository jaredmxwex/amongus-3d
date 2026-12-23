using System;
using System.Collections.Generic;
using UnityEngine;

/// Captura el micrófono y lo envía al anfitrión. En Android prueba primero el micrófono de llamada, que quita el eco.
public class VoiceCapture : MonoBehaviour
{
    public static VoiceCapture I { get; private set; }
    public bool Talking { get; private set; } public float Level { get; private set; } public string Device { get; private set; } = "";
    public static bool Muted { get => PlayerPrefs.GetInt("mic_mudo", 0) == 1; set => PlayerPrefs.SetInt("mic_mudo", value ? 1 : 0); }
    public static bool PushToTalk { get => PlayerPrefs.GetInt("mic_pulsar", 0) == 1; set => PlayerPrefs.SetInt("mic_pulsar", value ? 1 : 0); }
    public static float Volume { get => PlayerPrefs.GetFloat("voz_volumen", 1); set => PlayerPrefs.SetFloat("voz_volumen", value); }
    public static float Threshold { get => PlayerPrefs.GetFloat("mic_umbral", 0.012f); set => PlayerPrefs.SetFloat("mic_umbral", value); }
    public Func<int, float[]> fakeInput; // solo para pruebas

    /// Botón de hablar de la pantalla táctil.
    public static bool Held; public bool Denied { get; private set; }
    AndroidMic call; bool asked, plain; float silentFrom = -1;
    AudioClip mic; int read; ushort seq; int pred, index; float hold; readonly List<float> buffer = new List<float>(); double phase; float fakeNext, retry;

    void Awake() => I = this;
    void OnDisable() => StopMic();

    void OnApplicationPause(bool p) { if (p) { Held = false; StopMic(); } }
    /// Vuelve a pedir el permiso si se negó.
    public void AskAgain() { asked = false; retry = 0; }

    void StartMic()
    {
        if (!AndroidMic.Allowed) { Denied = true; Device = ""; if (!asked) { asked = true; AndroidMic.Ask(); } return; }
        Denied = false;
        if (!plain && (call = AndroidMic.Open()) != null) { Device = "Celular"; silentFrom = -1; return; }
        if (Microphone.devices.Length == 0) { Device = ""; return; }
        string want = PlayerPrefs.GetString("mic", ""); Device = Array.IndexOf(Microphone.devices, want) >= 0 ? want : Microphone.devices[0];
        Microphone.GetDeviceCaps(Device, out int min, out int max);
        int rate = min == 0 && max == 0 ? VoiceCodec.Rate : Mathf.Clamp(VoiceCodec.Rate, min, max);
        mic = Microphone.Start(Device, true, 1, rate); read = 0; phase = 0;
    }
    void StopMic() { if (call != null) { call.Dispose(); call = null; } if (mic != null) { Microphone.End(Device); mic = null; } Talking = false; buffer.Clear(); }

    public void NextDevice()
    {
        if (Application.isMobilePlatform) { if (AndroidMic.Allowed) { plain = !plain; StopMic(); StartMic(); } else { AndroidMic.Ask(); retry = 0; } return; } // llamada o normal
        string[] d = Microphone.devices; if (d.Length == 0) return;
        PlayerPrefs.SetString("mic", d[(Array.IndexOf(d, Device) + 1) % d.Length]); StopMic(); StartMic();
    }

    void Update()
    {
        Session s = Session.I;
        if (s == null || !s.InRoom) { StopMic(); return; }
        if (fakeInput != null)
        {
            while (Time.realtimeSinceStartup >= fakeNext) { fakeNext = Mathf.Max(fakeNext, Time.realtimeSinceStartup - 0.2f) + 0.04f; Send(fakeInput(VoiceCodec.Frame)); }
            Talking = true; return;
        }
        if (mic == null && call == null) { if (Time.realtimeSinceStartup < retry) return; retry = Time.realtimeSinceStartup + 3; StartMic(); if (mic == null && call == null) return; }
        if (call != null) { int had = buffer.Count; if (!call.Read(buffer)) { StopMic(); plain = true; return; } if (Dead(had)) { StopMic(); plain = true; return; } }
        else if (!ReadUnity()) return;
        bool pushed = Held; var key = UnityEngine.InputSystem.Keyboard.current; if (key != null && key.vKey.isPressed && !Ui.Typing) pushed = true;
        // Por el altavoz del celular, la voz de los demás vuelve a entrar: mientras hablan hay que hablar más fuerte.
        float gate = Threshold * (Application.isMobilePlatform && !AndroidMic.Headphones && OthersTalk() ? 2.5f : 1);
        while (buffer.Count >= VoiceCodec.Frame)
        {
            float[] f = buffer.GetRange(0, VoiceCodec.Frame).ToArray(); buffer.RemoveRange(0, VoiceCodec.Frame);
            float sum = 0; foreach (float v in f) sum += v * v; Level = Mathf.Sqrt(sum / f.Length);
            if (PushToTalk) hold = pushed ? 0.1f : 0; else if (Level > gate) hold = 0.4f; else hold -= 0.04f;
            Talking = !Muted && hold > 0;
            if (Talking) Send(f);
        }
    }
    static bool OthersTalk() { if (GameWorld.I != null) foreach (CrewAvatar a in GameWorld.I.avatars.Values) if (a != null && a.voice.Speaking) return true; return false; }
    /// Algunos aparatos abren el micrófono de llamada pero solo entregan silencio absoluto.
    bool Dead(int from)
    {
        for (int i = from; i < buffer.Count; i++) if (buffer[i] != 0) { silentFrom = float.MaxValue; return false; }
        if (silentFrom < 0) silentFrom = Time.realtimeSinceStartup; return Time.realtimeSinceStartup > silentFrom + 6;
    }

    bool ReadUnity()
    {
        if (!Microphone.IsRecording(Device)) { StopMic(); return false; }
        int pos = Microphone.GetPosition(Device), n = (pos - read + mic.samples) % mic.samples;
        if (n > 0)
        {
            var raw = new float[n * mic.channels]; mic.GetData(raw, read); read = pos;
            double step = (double)mic.frequency / VoiceCodec.Rate;
            for (; phase < n; phase += step) buffer.Add(raw[(int)phase * mic.channels]);
            phase -= n;
        }
        return true;
    }

    void Send(float[] f) => Session.I.SendRaw(VoiceCodec.Encode(f, ++seq, ref pred, ref index), false);
}
