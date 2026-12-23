using UnityEngine;

/// Color del jugador y animación de caminar del tripulante, copiada del video de referencia:
/// un ciclo dura unos 0,65 s y en cada zancada el cuerpo se inclina hacia delante y sube un poco.
public class Tripulante : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [Tooltip("Color del jugador. La sombra y la mochila se oscurecen solas.")]
    public Color color = new Color32(0xE3, 0x24, 0x2B, 255);
    public Transform leftLeg;
    public Transform rightLeg;
    public Renderer body;
    [Tooltip("Cuánto se abren las piernas, en grados.")]
    public float swing = 33f;
    [Tooltip("Cuánto se inclina el cuerpo hacia delante en cada zancada, en grados.")]
    public float lean = 10f;
    [Tooltip("Cuánto sube el cuerpo en cada zancada, en metros.")]
    public float bounce = 0.07f;
    [Tooltip("Ciclos por metro: 0,31 da un ciclo de 0,65 s a velocidad normal (5 m/s).")]
    public float cyclesPerMeter = 0.31f;
    [Tooltip("Los fantasmas flotan en vez de caminar.")]
    public bool floating;

    /// Forma de caminar: 0 clásico, 1 saltitos, 2 pato, 3 zancadas, 4 robot, 5 marcha, 6 sigiloso.
    int walk;
    public void SetWalk(int style) => walk = style;
    static readonly float[] Rhythm = { 1, 0.8f, 1.25f, 0.68f, 1, 0.9f, 1.15f };

    Vector3 lastPosition, leftHip, rightHip;
    float phase, amount;
    bool ready;

    void Awake()
    {
        Setup();
        ApplyColor();
    }

    void Setup()
    {
        if (ready || leftLeg == null || rightLeg == null) return;
        leftHip = leftLeg.localPosition;
        rightHip = rightLeg.localPosition;
        ready = true;
    }

    void OnEnable() => lastPosition = transform.position;
    void OnValidate() => ApplyColor();

    public void SetColor(Color newColor)
    {
        color = newColor;
        ApplyColor();
    }

    public void ApplyColor()
    {
        // Orden de materiales del cuerpo: 0 base, 1 sombra, 2 panel de la mochila.
        if (body != null)
        {
            Tint(body, 0, 1f);
            Tint(body, 1, 0.74f);
            Tint(body, 2, 0.535f);
        }
        if (leftLeg != null) Tint(leftLeg.GetComponent<Renderer>(), 0, 1f);
        if (rightLeg != null) Tint(rightLeg.GetComponent<Renderer>(), 0, 1f);
    }

    void Tint(Renderer target, int material, float brightness)
    {
        if (target == null) return;
        var block = new MaterialPropertyBlock();
        block.SetColor(BaseColor, new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a));
        target.SetPropertyBlock(block, material);
    }

    void LateUpdate()
    {
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;
        delta.y = 0;
        float distance = delta.magnitude;
        if (distance > 2f) distance = 0; // teletransporte, no cuenta como paso

        bool moving = !floating && distance > 0.2f * Time.deltaTime;
        phase += distance * cyclesPerMeter * Rhythm[walk] * Mathf.PI * 2f;
        amount = Mathf.MoveTowards(amount, moving ? 1f : 0f, Time.deltaTime * 8f);
        Pose(phase, amount);
        if (floating) body.transform.parent.localPosition = new Vector3(0, 0.25f + Mathf.Sin(Time.time * 2f) * 0.08f, 0);
    }

    /// Coloca al tripulante en un punto del ciclo (en radianes).
    public void Pose(float cycle, float weight)
    {
        Setup();
        if (!ready) return;
        if (walk == 4) cycle = Mathf.Round(cycle / (Mathf.PI / 4)) * (Mathf.PI / 4);
        float stride = Mathf.Cos(cycle), side = Mathf.Sin(cycle);
        float open = stride * stride * weight; // 1 con las piernas abiertas, 0 al cruzarse
        float front = lean * open, rise = bounce * open, turn = 0, roll = 0, legs = swing;
        switch (walk)
        {
            case 1: rise = 0.24f * Mathf.Abs(side) * weight; legs = swing * 0.6f; front = 4 * weight; break;
            case 2: roll = 13 * side * weight; turn = 9 * stride * weight; legs = swing * 0.75f; front = 0; break;
            case 3: legs = swing * 1.55f; front = lean * 1.6f * open; rise = 0.11f * open; break;
            case 4: front = 0; rise = 0; roll = 5 * Mathf.Sign(side) * (1 - open) * weight; break;
            case 5: legs = swing * 1.4f; front = -7 * weight; rise = 0.06f * open; break;
            case 6: legs = swing * 0.8f; front = 24 * weight; rise = 0.03f * open; turn = 5 * stride * weight; break;
        }
        Vector3 hip = new Vector3(0, leftHip.y, 0), up = new Vector3(0, rise, 0);
        Quaternion tilt = Quaternion.Euler(front, turn, roll);

        body.transform.localPosition = hip + up - tilt * hip;
        body.transform.localRotation = tilt;
        leftLeg.localPosition = hip + up + tilt * (leftHip - hip);
        rightLeg.localPosition = hip + up + tilt * (rightHip - hip);
        leftLeg.localRotation = tilt * Quaternion.Euler(Leg(stride) * legs * weight - (walk == 6 ? front : 0), 0, 0);
        rightLeg.localRotation = tilt * Quaternion.Euler(Leg(-stride) * legs * weight - (walk == 6 ? front : 0), 0, 0);
    }

    // En la marcha la pierna sube mucho hacia delante y casi no va hacia atrás.
    float Leg(float s) => walk == 5 && s > 0 ? s * 0.25f : s;
}
