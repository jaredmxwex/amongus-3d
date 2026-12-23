using UnityEngine;

/// Punto del mapa donde se hace una tarea, se arregla un sabotaje o se llama a reunión.
public class Station : MonoBehaviour
{
    public int index; public Vector3 stand; public Renderer lamp;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_EmissionColor");
    Color shown = Color.clear;
    public StationDef Def => SkeldMap.Stations[index];

    public void Light(Color c)
    {
        if (lamp == null || c == shown) return;
        shown = c; var b = new MaterialPropertyBlock(); b.SetColor(BaseColor, c); b.SetColor(Emission, c); lamp.SetPropertyBlock(b);
    }
}
