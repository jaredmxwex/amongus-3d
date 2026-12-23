using System;
using System.Collections.Generic;
using UnityEngine;

/// Micrófono de Android en modo «llamada»: el propio celular quita el eco de su altavoz y el ruido.
/// Si el aparato no lo permite, VoiceCapture usa el micrófono normal de Unity.
public class AndroidMic : IDisposable
{
#if UNITY_ANDROID && !UNITY_EDITOR
    const int VoiceCommunication = 7, Mono = 16, Pcm16 = 2, NonBlocking = 1, Recording = 3; const int Chunk = VoiceCodec.Rate / 5;
    AndroidJavaObject rec; AndroidJavaObject echo; IntPtr array, read;
    static float checkedAt = -9; static bool phones;

    public static bool Allowed => UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone);
    public static void Ask() => UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);

    public static AndroidMic Open()
    {
        var m = new AndroidMic();
        try
        {
            m.rec = new AndroidJavaObject("android.media.AudioRecord", VoiceCommunication, VoiceCodec.Rate, Mono, Pcm16, VoiceCodec.Rate * 2);
            if (m.rec.Call<int>("getState") != 1) { m.Dispose(); return null; }
            try { using var fx = new AndroidJavaClass("android.media.audiofx.AcousticEchoCanceler"); if (fx.CallStatic<bool>("isAvailable")) { m.echo = fx.CallStatic<AndroidJavaObject>("create", m.rec.Call<int>("getAudioSessionId")); m.echo?.Call<int>("setEnabled", true); } } catch (Exception e) { Debug.LogWarning("Sin cancelación de eco: " + e.Message); }
            m.rec.Call("startRecording"); if (m.rec.Call<int>("getRecordingState") != Recording) { m.Dispose(); return null; }
            IntPtr c = AndroidJNI.GetObjectClass(m.rec.GetRawObject()); m.read = AndroidJNI.GetMethodID(c, "read", "([SIII)I"); AndroidJNI.DeleteLocalRef(c);
            IntPtr a = AndroidJNI.NewShortArray(Chunk); m.array = AndroidJNI.NewGlobalRef(a); AndroidJNI.DeleteLocalRef(a); return m;
        }
        catch (Exception e) { Debug.LogWarning("No se pudo abrir el micrófono de llamada: " + e.Message); m.Dispose(); return null; }
    }

    /// Añade lo grabado desde la última vez. Devuelve falso si el micrófono dejó de funcionar.
    public bool Read(List<float> to)
    {
        for (int k = 0; k < 6; k++)
        {
            int n = AndroidJNI.CallIntMethod(rec.GetRawObject(), read, new[] { new jvalue { l = array }, new jvalue { i = 0 }, new jvalue { i = Chunk }, new jvalue { i = NonBlocking } });
            if (n < 0) return false; if (n == 0) return true; short[] s = AndroidJNI.FromShortArray(array); for (int i = 0; i < n; i++) to.Add(s[i] / 32768f); if (n < Chunk) return true;
        }
        return true;
    }

    /// Con audífonos no hay eco que evitar.
    public static bool Headphones
    {
        get
        {
            if (Time.realtimeSinceStartup < checkedAt + 2) return phones; checkedAt = Time.realtimeSinceStartup; phones = false;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var act = player.GetStatic<AndroidJavaObject>("currentActivity"); using var audio = act.Call<AndroidJavaObject>("getSystemService", "audio");
                foreach (AndroidJavaObject d in audio.Call<AndroidJavaObject[]>("getDevices", 2)) { int t = d.Call<int>("getType"); if (t == 3 || t == 4 || t == 7 || t == 8 || t == 22 || t == 26) phones = true; d.Dispose(); } // cable, Bluetooth o USB
            }
            catch (Exception e) { Debug.LogWarning("No se pudo saber si hay audífonos: " + e.Message); }
            return phones;
        }
    }

    public void Dispose()
    {
        try { rec?.Call("stop"); } catch (Exception) { }
        try { echo?.Call("release"); rec?.Call("release"); } catch (Exception) { }
        echo?.Dispose(); rec?.Dispose(); rec = null; echo = null; if (array != IntPtr.Zero) AndroidJNI.DeleteGlobalRef(array); array = IntPtr.Zero;
    }
#else
    public static bool Allowed => true; public static bool Headphones => true;
    public static void Ask() { }
    public static AndroidMic Open() => null;
    public bool Read(List<float> to) => false;
    public void Dispose() { }
#endif
}
