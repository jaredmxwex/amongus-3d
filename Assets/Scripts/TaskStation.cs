using UnityEngine;

/// Una tarea del mapa: acércate y mantén E hasta completarla.
public class TaskStation : MonoBehaviour
{
    public string taskName = "Tarea";
    public float holdSeconds = 2f;
    public float range = 2.2f;
    public Renderer indicator;
    public Color pendingColor = new Color(1f, 0.75f, 0.1f);
    public Color doneColor = new Color(0.2f, 0.9f, 0.35f);

    public bool IsDone { get; private set; }
    public float Progress { get; private set; }

    void Start() => Paint(pendingColor);

    public void Hold(float deltaTime)
    {
        if (IsDone) return;
        Progress = Mathf.Clamp01(Progress + deltaTime / Mathf.Max(0.01f, holdSeconds));
        if (Progress >= 1f)
        {
            IsDone = true;
            Paint(doneColor);
        }
    }

    public void Release()
    {
        if (!IsDone) Progress = 0f;
    }

    void Paint(Color color)
    {
        if (indicator != null) indicator.material.color = color;
    }
}
