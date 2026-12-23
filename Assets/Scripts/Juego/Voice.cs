using System;
using System.Collections.Generic;
using UnityEngine;

/// Compresión IMA ADPCM: 16 kHz en mono, 4 bits por muestra (unos 8 KB/s al hablar).
public static class VoiceCodec
{
    public const int Rate = 16000, Frame = 640; // 40 ms
    static readonly int[] Index = { -1, -1, -1, -1, 2, 4, 6, 8 };
    static readonly int[] Steps = {
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
        337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
        5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767 };

    static int Step(int code, ref int pred, ref int index)
    {
        int step = Steps[index], d = step >> 3;
        if ((code & 1) != 0) d += step >> 2;
        if ((code & 2) != 0) d += step >> 1;
        if ((code & 4) != 0) d += step;
        pred = Mathf.Clamp((code & 8) != 0 ? pred - d : pred + d, -32768, 32767);
        index = Mathf.Clamp(index + Index[code & 7], 0, 88);
        return pred;
    }

    /// Paquete: tipo, secuencia (2), predictor (2), índice (1), datos. Cada paquete se entiende solo, aunque se pierda el anterior.
    public static byte[] Encode(float[] s, ushort seq, ref int pred, ref int index)
    {
        var d = new byte[6 + s.Length / 2];
        d[0] = (byte)M.Voice; d[1] = (byte)seq; d[2] = (byte)(seq >> 8); d[3] = (byte)pred; d[4] = (byte)(pred >> 8); d[5] = (byte)index;
        for (int i = 0; i < s.Length; i++)
        {
            int v = Mathf.Clamp((int)(s[i] * 32767), -32768, 32767), diff = v - pred, step = Steps[index], code = 0;
            if (diff < 0) { code = 8; diff = -diff; }
            if (diff >= step) { code |= 4; diff -= step; }
            if (diff >= step >> 1) { code |= 2; diff -= step >> 1; }
            if (diff >= step >> 2) code |= 1;
            Step(code, ref pred, ref index);
            d[6 + i / 2] |= (byte)((i & 1) == 0 ? code : code << 4);
        }
        return d;
    }

    /// 'offset' salta los bytes previos a la secuencia.
    public static float[] Decode(byte[] d, int offset, out ushort seq)
    {
        seq = (ushort)(d[offset] | d[offset + 1] << 8);
        int pred = (short)(d[offset + 2] | d[offset + 3] << 8), index = Mathf.Clamp(d[offset + 4], 0, 88), at = offset + 5;
        var s = new float[(d.Length - at) * 2];
        for (int i = 0; i < s.Length; i++) s[i] = Step((i & 1) == 0 ? d[at + i / 2] & 15 : d[at + i / 2] >> 4, ref pred, ref index) / 32768f;
        return s;
    }
}

/// Reproduce la voz de un jugador desde su personaje.
public class VoicePlayer : MonoBehaviour
{
    const int Length = VoiceCodec.Rate * 2, Delay = VoiceCodec.Rate * 12 / 100;
    AudioSource source; AudioLowPassFilter muffle; AudioClip clip; int write, queued; float lastPlay; int lastPos; ushort lastSeq; bool playing;
    public float Level { get; private set; } public int Frames { get; private set; }
    public bool Speaking => Time.realtimeSinceStartup - lastHeard < 0.25f; float lastHeard = -9;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>(); muffle = gameObject.AddComponent<AudioLowPassFilter>(); muffle.cutoffFrequency = 22000;
        clip = AudioClip.Create("voz", Length, 1, VoiceCodec.Rate, false);
        source.clip = clip; source.loop = true; source.playOnAwake = false; source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 1.5f; source.dopplerLevel = 0;
    }

    public void Configure(bool spatial, float range, bool blocked, float volume)
    {
        source.spatialBlend = spatial ? 1 : 0; source.maxDistance = Mathf.Max(2, range);
        source.volume = volume * (blocked ? 0.35f : 1); muffle.cutoffFrequency = blocked ? 900 : 22000;
    }

    public void Push(float[] s, ushort seq)
    {
        if (playing && (short)(seq - lastSeq) <= 0) return; // repetido o atrasado
        lastSeq = seq; lastHeard = Time.realtimeSinceStartup; Frames++;
        float sum = 0; foreach (float v in s) sum += v * v; Level = Mathf.Sqrt(sum / s.Length);
        if (queued > VoiceCodec.Rate / 2) return; // demasiado retraso: se descarta
        clip.SetData(s, write); write = (write + s.Length) % Length; queued += s.Length;
        if (!playing && queued >= Delay) { source.timeSamples = (write - queued + Length) % Length; lastPos = source.timeSamples; source.Play(); playing = true; }
    }

    void Update()
    {
        if (!playing) return;
        int pos = source.timeSamples; queued -= (pos - lastPos + Length) % Length; lastPos = pos;
        if (queued > 0) return;
        source.Stop(); playing = false; queued = 0; write = 0; clip.SetData(new float[Length], 0);
    }
}
