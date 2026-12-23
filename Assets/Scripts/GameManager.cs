using UnityEngine;
using UnityEngine.InputSystem;

/// Lleva la cuenta de las tareas y dibuja la interfaz básica.
public class GameManager : MonoBehaviour
{
    public Transform player;

    TaskStation[] tasks;
    TaskStation nearest;

    public int DoneCount { get; private set; }
    public int TotalTasks => tasks == null ? 0 : tasks.Length;

    void Start()
    {
        tasks = GetComponentsInChildren<TaskStation>();
    }

    void Update()
    {
        if (player == null) return;

        TaskStation previous = nearest;
        nearest = null;
        float best = float.MaxValue;
        DoneCount = 0;
        foreach (TaskStation task in tasks)
        {
            if (task.IsDone) { DoneCount++; continue; }
            float d = Vector3.Distance(player.position, task.transform.position);
            if (d <= task.range && d < best) { best = d; nearest = task; }
        }

        if (previous != null && previous != nearest) previous.Release();
        if (nearest == null) return;

        bool holding = Keyboard.current != null && Keyboard.current.eKey.isPressed;
        if (holding) nearest.Hold(Time.deltaTime);
        else nearest.Release();
    }

    void OnGUI()
    {
        if (tasks == null) return;

        // Escala la interfaz según la altura de la pantalla.
        float scale = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        float width = Screen.width / scale;
        float height = Screen.height / scale;

        GUILayout.BeginArea(new Rect(16, 16, 260, 40 + tasks.Length * 24), GUI.skin.box);
        GUILayout.Label($"Tareas: {DoneCount}/{tasks.Length}");
        foreach (TaskStation task in tasks)
            GUILayout.Label((task.IsDone ? "[x] " : "[  ] ") + task.taskName);
        GUILayout.EndArea();

        if (tasks.Length > 0 && DoneCount == tasks.Length)
            GUI.Box(new Rect(width / 2 - 150, 40, 300, 30), "¡Ganó la tripulación!");
        else if (nearest != null)
            GUI.Box(new Rect(width / 2 - 170, height - 80, 340, 30),
                $"Mantén E: {nearest.taskName}  {Mathf.RoundToInt(nearest.Progress * 100)}%");
    }
}
