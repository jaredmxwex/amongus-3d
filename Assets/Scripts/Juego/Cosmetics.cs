using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum Slot { Hat, Visor, Skin, Pet, Plate, Walk }

/// Aspecto de un jugador: color y lo que lleva puesto. Viaja a todos los de la sala.
public struct Look : IEquatable<Look>
{
    public byte color, hat, visor, skin, pet, plate, walk;
    public static implicit operator Look(int c) => new Look { color = (byte)c };
    public byte this[Slot s]
    {
        get => s switch { Slot.Hat => hat, Slot.Visor => visor, Slot.Skin => skin, Slot.Pet => pet, Slot.Plate => plate, _ => walk };
        set { switch (s) { case Slot.Hat: hat = value; break; case Slot.Visor: visor = value; break; case Slot.Skin: skin = value; break; case Slot.Pet: pet = value; break; case Slot.Plate: plate = value; break; default: walk = value; break; } }
    }
    /// Solo lo que se ve en un retrato.
    public Look Worn => new Look { color = color, hat = hat, visor = visor, skin = skin };
    public void Write(BinaryWriter w) { w.Write(color); for (int i = 0; i < 6; i++) w.Write(this[(Slot)i]); }
    /// Si llega un número que no existe, se queda sin nada.
    public static Look Read(BinaryReader r) { Look l = r.ReadByte() % Palette.Colors.Length; for (int i = 0; i < 6; i++) { byte v = r.ReadByte(); l[(Slot)i] = v < Cosmetics.Names[i].Length ? v : (byte)0; } return l; }
    ulong Key => color | (ulong)hat << 8 | (ulong)visor << 16 | (ulong)skin << 24 | (ulong)pet << 32 | (ulong)plate << 40 | (ulong)walk << 48;
    public bool Equals(Look o) => Key == o.Key; public override bool Equals(object o) => o is Look l && Equals(l); public override int GetHashCode() => Key.GetHashCode();
}

/// Sombreros, viseras, trajes, mascotas, placas y formas de caminar. Todo se arma con piezas 3D sobre el personaje.
public static class Cosmetics
{
    public static readonly string[] SlotNames = { "Sombrero", "Visera", "Traje", "Mascota", "Placa", "Caminar" };
    public static readonly string[][] Names = {
        new[] { "Ninguno", "Sombrero de copa", "Gorra", "Corona", "Fiesta", "Chef", "Casco de obra", "Cuernos", "Vikingo", "Aureola", "Navidad", "Antena", "Brote", "Flor", "Cresta", "Vaquero", "Mago", "Audífonos", "Policía", "Huevo frito", "Banana", "Calabaza", "Moño", "Orejas de gato" },
        new[] { "Ninguna", "Lentes", "Lentes de sol", "Lentes 3D", "Monóculo", "Bigote", "Mascarilla", "Antifaz", "Parche", "Ojos locos", "Curita", "Corazones" },
        new[] { "Ninguno", "Elegante", "Doctor", "Policía", "Capitán", "Militar", "Mecánico", "Chef", "Prisionero", "Superhéroe", "Hawaiano", "Esqueleto", "Navidad", "Astronauta" },
        new[] { "Ninguna", "Minitripulante", "Perro", "Gato", "Robot", "Slime", "Ovni", "Pato", "Hámster" },
        new[] { "Blanca", "Espacio", "Peligro", "Madera", "Llamas", "Arcoíris", "Hielo", "Camuflaje", "Oro", "Corazones" },
        new[] { "Clásico", "Saltitos", "Pato", "Zancadas", "Robot", "Marcha", "Sigiloso" },
    };

    /// Pone piezas sobre un padre, todas con el mismo estilo.
    class Kit
    {
        public Transform at; public bool outline; public float alpha = 1, shade = 1;
        Transform Make(Mesh m, float x, float y, float z, float w, float h, float d, int rgb, float rx, float ry, float rz, bool line)
        { Color c = Paint.C(rgb) * shade; c.a = alpha; return Stage.Piece(m, at, new Vector3(x, y, z), new Vector3(w, h, d), c, new Vector3(rx, ry, rz), outline && line); }
        public Transform Box(float x, float y, float z, float w, float h, float d, int rgb, float rx = 0, float ry = 0, float rz = 0, bool line = true) => Make(Stage.MeshOf(PrimitiveType.Cube), x, y, z, w, h, d, rgb, rx, ry, rz, line);
        public Transform Ball(float x, float y, float z, float w, float h, float d, int rgb, bool line = true) => Make(Stage.MeshOf(PrimitiveType.Sphere), x, y, z, w, h, d, rgb, 0, 0, 0, line);
        public Transform Tube(float x, float y, float z, float w, float h, float d, int rgb, float rx = 0, float ry = 0, float rz = 0, bool line = true) => Make(Stage.MeshOf(PrimitiveType.Cylinder), x, y, z, w, h / 2, d, rgb, rx, ry, rz, line);
        public Transform Cone(float x, float y, float z, float w, float h, float d, int rgb, float rx = 0, float ry = 0, float rz = 0, bool line = true) => Make(Stage.Cone, x, y, z, w, h, d, rgb, rx, ry, rz, line);
        public Transform Ring(float x, float y, float z, float w, float h, float d, int rgb, float rx = 0, float ry = 0, float rz = 0) => Make(Stage.Ring, x, y, z, w, h, d, rgb, rx, ry, rz, false);
    }

    const string Holder = "Ropa";
    static Transform Fresh(Transform p)
    {
        for (int i = p.childCount - 1; i >= 0; i--) if (p.GetChild(i).name == Holder) { p.GetChild(i).name = "Viejo"; p.GetChild(i).gameObject.SetActive(false); UnityEngine.Object.Destroy(p.GetChild(i).gameObject); }
        var g = new GameObject(Holder); g.transform.SetParent(p, false); return g.transform;
    }

    /// Viste al personaje. Las piezas siguen al cuerpo y a las piernas al caminar.
    public static void Dress(Tripulante t, Look look, bool outline, float alpha = 1, float shade = 1)
    {
        var k = new Kit { at = Fresh(t.body.transform), outline = outline, alpha = alpha, shade = shade };
        Hat(k, look.hat); Visor(k, look.visor); int legs = Skin(k, look.skin);
        if (!outline) Stage.Merge(k.at, alpha);
        foreach (Transform leg in new[] { t.leftLeg, t.rightLeg }) { k.at = Fresh(leg); if (legs >= 0) k.Box(0, -0.195f, 0, 0.38f, 0.4f, 0.38f, legs); if (look.skin == 11) k.Box(0, -0.2f, 0.195f, 0.08f, 0.3f, 0.02f, 0xF2F0E6, 0, 0, 0, false); if (!outline) Stage.Merge(k.at, alpha); }
        t.SetWalk(look.walk);
    }

    // El cuerpo mide 0,85 x 1 x 0,70 y va de y = 0,4 a 1,4; el visor está a y = 1,05 y sobresale hasta z = 0,47.
    static void Hat(Kit k, int n)
    {
        switch (n)
        {
            case 1: k.Tube(0, 1.42f, 0, 0.98f, 0.05f, 0.98f, 0x23232B); k.Tube(0, 1.68f, 0, 0.64f, 0.5f, 0.64f, 0x2B2B35); k.Tube(0, 1.52f, 0, 0.66f, 0.11f, 0.66f, 0xC5232E, 0, 0, 0, false); break;
            case 2: k.Ball(0, 1.4f, -0.02f, 0.86f, 0.5f, 0.76f, 0x2F6FD0); k.Box(0, 1.45f, 0.48f, 0.62f, 0.05f, 0.42f, 0x1E4C96, 6); k.Ball(0, 1.65f, -0.02f, 0.09f, 0.07f, 0.09f, 0xF2F2F2, false); break;
            case 3: k.Tube(0, 1.48f, 0, 0.68f, 0.16f, 0.68f, 0xF3BE2B); for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; float x = Mathf.Sin(a) * 0.29f, z = Mathf.Cos(a) * 0.29f; k.Cone(x, 1.66f, z, 0.2f, 0.22f, 0.2f, 0xF3BE2B); k.Ball(x, 1.78f, z, 0.08f, 0.08f, 0.08f, i % 2 == 0 ? 0xE23B4C : 0x3BA4E2, false); } break;
            case 4: k.Cone(0, 1.72f, 0, 0.56f, 0.64f, 0.56f, 0xE84AA0); k.Ring(0, 1.56f, 0, 0.5f, 0.5f, 0.5f, 0xFFD94A); k.Ring(0, 1.76f, 0, 0.32f, 0.4f, 0.32f, 0x53D3F0); k.Ball(0, 2.05f, 0, 0.16f, 0.16f, 0.16f, 0xFFF28A); break;
            case 5: k.Tube(0, 1.5f, 0, 0.66f, 0.22f, 0.66f, 0xF4F4F0); k.Ball(0, 1.76f, 0, 0.82f, 0.42f, 0.82f, 0xFFFFFF); k.Ball(0.2f, 1.82f, 0.14f, 0.42f, 0.34f, 0.42f, 0xF7F7F3, false); k.Ball(-0.2f, 1.82f, 0.1f, 0.42f, 0.34f, 0.42f, 0xF7F7F3, false); break;
            case 6: k.Ball(0, 1.4f, 0, 0.92f, 0.6f, 0.84f, 0xF5C21B); k.Tube(0, 1.43f, 0.06f, 1.0f, 0.04f, 0.98f, 0xE0AC0E); k.Box(0, 1.55f, 0, 0.14f, 0.34f, 0.8f, 0xFFD64A, 0, 0, 0, false); break;
            case 7: foreach (int s in new[] { -1, 1 }) { k.Cone(s * 0.28f, 1.53f, 0.05f, 0.2f, 0.36f, 0.2f, 0xB3202C, 0, 0, -s * 22); k.Cone(s * 0.4f, 1.74f, 0.05f, 0.11f, 0.24f, 0.11f, 0x7E121C, 0, 0, s * 8); } break;
            case 8: k.Ball(0, 1.4f, 0, 0.88f, 0.62f, 0.8f, 0x8D99A6); k.Tube(0, 1.43f, 0, 0.92f, 0.08f, 0.84f, 0xC99A3C); foreach (int s in new[] { -1, 1 }) { k.Cone(s * 0.54f, 1.6f, 0, 0.2f, 0.32f, 0.2f, 0xF3EBD6, 0, 0, -s * 62); k.Cone(s * 0.7f, 1.8f, 0, 0.14f, 0.28f, 0.14f, 0xF3EBD6, 0, 0, s * 6); } break;
            case 9: k.Ring(0, 1.74f, 0, 0.72f, 0.8f, 0.72f, 0xFFE25A, 10); break;
            case 10: k.Tube(0, 1.45f, 0, 0.86f, 0.15f, 0.8f, 0xFFFFFF); k.Cone(0.04f, 1.74f, 0, 0.7f, 0.5f, 0.66f, 0xD62431, 0, 0, -10); k.Cone(0.24f, 1.94f, 0, 0.26f, 0.3f, 0.26f, 0xD62431, 0, 0, -70, false); k.Ball(0.4f, 1.96f, 0, 0.18f, 0.18f, 0.18f, 0xFFFFFF); break;
            case 11: k.Tube(0, 1.44f, 0, 0.24f, 0.08f, 0.24f, 0x3B424C); k.Tube(0, 1.66f, 0, 0.045f, 0.42f, 0.045f, 0x8D99A6); k.Ball(0, 1.9f, 0, 0.16f, 0.16f, 0.16f, 0xF03040); break;
            case 12: k.Tube(0, 1.52f, 0, 0.05f, 0.26f, 0.05f, 0x4E9A34); k.Ball(0.16f, 1.68f, 0, 0.32f, 0.08f, 0.2f, 0x66C843); k.Ball(-0.16f, 1.72f, 0, 0.32f, 0.08f, 0.2f, 0x7BDC55); break;
            case 13: k.Tube(0, 1.5f, 0, 0.04f, 0.22f, 0.04f, 0x3E8E3A); for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; k.Ball(Mathf.Sin(a) * 0.17f, 1.72f + Mathf.Cos(a) * 0.17f, 0, 0.2f, 0.2f, 0.07f, 0xFF7FC0); } k.Ball(0, 1.72f, 0.03f, 0.18f, 0.18f, 0.1f, 0xFFD23C); break;
            case 14: for (int i = 0; i < 5; i++) k.Box(0, 1.5f + 0.1f * Mathf.Sin((i + 0.5f) / 5 * Mathf.PI), 0.28f - i * 0.15f, 0.11f, 0.4f + 0.12f * Mathf.Sin((i + 0.5f) / 5 * Mathf.PI), 0.16f, i % 2 == 0 ? 0x37D65B : 0x22B847, -18 + i * 8); break;
            case 15: k.Tube(0, 1.43f, 0, 1.22f, 0.05f, 1.02f, 0x8A5A2B); k.Ball(0, 1.5f, 0, 0.66f, 0.62f, 0.6f, 0x9C6A35); k.Tube(0, 1.5f, 0, 0.69f, 0.08f, 0.63f, 0x3E2716, 0, 0, 0, false); k.Box(0, 1.5f, 0.32f, 0.12f, 0.1f, 0.03f, 0xF1C232, 0, 0, 0, false); break;
            case 16: k.Tube(0, 1.43f, 0, 1.14f, 0.05f, 1.06f, 0x3B2A86); k.Cone(0, 1.82f, 0, 0.7f, 0.8f, 0.66f, 0x4A36A8); k.Tube(0, 1.5f, 0, 0.7f, 0.07f, 0.66f, 0xF2C230, 0, 0, 0, false); foreach (var p in new[] { (0.1f, 1.68f, 0.23f), (-0.11f, 1.82f, 0.16f), (0.03f, 1.97f, 0.1f) }) k.Box(p.Item1, p.Item2, p.Item3, 0.075f, 0.075f, 0.03f, 0xFFE66B, -20, 0, 45, false); break;
            case 17: k.Box(0, 1.44f, 0, 0.9f, 0.07f, 0.12f, 0x25282F); foreach (int s in new[] { -1, 1 }) { k.Box(s * 0.45f, 1.25f, 0, 0.06f, 0.4f, 0.1f, 0x25282F); k.Tube(s * 0.48f, 1.03f, 0, 0.34f, 0.13f, 0.34f, 0xE23B4C, 0, 0, 90); } k.Box(0.46f, 0.92f, 0.28f, 0.04f, 0.04f, 0.4f, 0x25282F, 12, -8, 0, false); break;
            case 18: k.Tube(0, 1.45f, 0, 0.78f, 0.12f, 0.72f, 0x1B2A55); k.Tube(0, 1.57f, 0.02f, 0.98f, 0.14f, 0.9f, 0x24376E); k.Box(0, 1.42f, 0.42f, 0.6f, 0.04f, 0.26f, 0x101522, 12); k.Ball(0, 1.53f, 0.42f, 0.14f, 0.16f, 0.06f, 0xF3C536); break;
            case 19: k.Ball(0, 1.42f, 0.02f, 0.94f, 0.07f, 0.84f, 0xFFFFFF); k.Ball(0.28f, 1.42f, 0.24f, 0.44f, 0.06f, 0.4f, 0xFFFFFF, false); k.Ball(-0.04f, 1.46f, 0.02f, 0.4f, 0.22f, 0.4f, 0xFFB81E); break;
            case 20: for (int i = 0; i < 5; i++) { float a = (i - 2) * 24 * Mathf.Deg2Rad; k.Box(Mathf.Sin(a) * 0.5f, 1.15f + Mathf.Cos(a) * 0.46f, 0, 0.22f, 0.17f - Mathf.Abs(i - 2) * 0.02f, 0.18f, 0xFFDD3C, 0, 0, -(i - 2) * 24); } k.Box(0.5f, 1.3f, 0, 0.07f, 0.1f, 0.07f, 0x5B3B1C, 0, 0, -58); break;
            case 21: k.Ball(0, 1.6f, 0, 0.78f, 0.56f, 0.72f, 0xF0801E); foreach (int s in new[] { -1, 1 }) k.Ball(s * 0.2f, 1.6f, 0, 0.5f, 0.57f, 0.74f, 0xE06F12, false); k.Tube(0, 1.92f, 0, 0.1f, 0.18f, 0.1f, 0x3E7A2C, 10); foreach (int s in new[] { -1, 1 }) k.Box(s * 0.15f, 1.66f, 0.33f, 0.13f, 0.12f, 0.08f, 0x30150A, 0, 0, 45, false); k.Box(0, 1.5f, 0.34f, 0.32f, 0.07f, 0.07f, 0x30150A, 0, 0, 0, false); break;
            case 22: foreach (int s in new[] { -1, 1 }) k.Cone(s * 0.2f, 1.55f, 0.1f, 0.3f, 0.36f, 0.14f, 0xF0508F, 0, 0, s * 90); k.Ball(0, 1.55f, 0.1f, 0.15f, 0.17f, 0.17f, 0xC83270); break;
            case 23: k.Box(0, 1.42f, 0.02f, 0.84f, 0.04f, 0.08f, 0x2B2E36); foreach (int s in new[] { -1, 1 }) { k.Cone(s * 0.27f, 1.57f, 0.02f, 0.3f, 0.3f, 0.14f, 0x2B2E36, 0, 0, -s * 8); k.Cone(s * 0.27f, 1.55f, 0.07f, 0.17f, 0.2f, 0.08f, 0xF59AB4, 0, 0, -s * 8, false); } break;
        }
    }

    /// Un sombrero suelto, para decorar la nave.
    public static void HatProp(Transform at, int hat, float scale) { var g = new GameObject("Sombrero").transform; g.SetParent(at, false); g.localScale = Vector3.one * scale; g.localPosition = Vector3.down * 1.4f * scale; Hat(new Kit { at = g }, hat); Stage.Merge(g, 1); }

    static void Visor(Kit k, int n)
    {
        const float z = 0.5f, y = 1.05f;
        switch (n)
        {
            case 1: foreach (int s in new[] { -1, 1 }) k.Ring(s * 0.16f, y, z, 0.28f, 0.5f, 0.28f, 0x22252C, 90); k.Box(0, y, z, 0.08f, 0.03f, 0.03f, 0x22252C, 0, 0, 0, false); foreach (int s in new[] { -1, 1 }) k.Box(s * 0.37f, y + 0.02f, 0.36f, 0.16f, 0.03f, 0.28f, 0x22252C, 0, 0, 0, false); break;
            case 2: foreach (int s in new[] { -1, 1 }) k.Box(s * 0.165f, y + 0.02f, z, 0.29f, 0.2f, 0.05f, 0x14161B); k.Box(0, y + 0.1f, z, 0.68f, 0.05f, 0.05f, 0x14161B, 0, 0, 0, false); foreach (int s in new[] { -1, 1 }) k.Box(s * 0.12f - 0.05f, y + 0.04f, z + 0.03f, 0.04f, 0.13f, 0.01f, 0x6B7686, 0, 0, -25, false); break;
            case 3: k.Box(0, y + 0.02f, z - 0.005f, 0.7f, 0.25f, 0.04f, 0xF5F5F5); k.Box(-0.165f, y + 0.02f, z + 0.015f, 0.25f, 0.16f, 0.03f, 0x2E6BE0, 0, 0, 0, false); k.Box(0.165f, y + 0.02f, z + 0.015f, 0.25f, 0.16f, 0.03f, 0xE03440, 0, 0, 0, false); break;
            case 4: k.Ring(0.14f, y, z, 0.32f, 0.6f, 0.32f, 0xF1C232, 90); k.Box(0.31f, y - 0.2f, z - 0.02f, 0.02f, 0.3f, 0.02f, 0xF1C232, 0, 0, 8, false); break;
            case 5: foreach (int s in new[] { -1, 1 }) { k.Ball(s * 0.11f, y - 0.17f, z, 0.26f, 0.13f, 0.1f, 0x4A2C17); k.Cone(s * 0.27f, y - 0.15f, z, 0.1f, 0.18f, 0.08f, 0x4A2C17, 0, 0, -s * 70); } break;
            case 6: k.Box(0, y - 0.1f, z, 0.62f, 0.26f, 0.07f, 0xCFE9F5); for (int i = 0; i < 3; i++) k.Box(0, y - 0.17f + i * 0.07f, z + 0.04f, 0.56f, 0.015f, 0.01f, 0x8FBFD4, 0, 0, 0, false); foreach (int s in new[] { -1, 1 }) k.Box(s * 0.4f, y - 0.04f, 0.3f, 0.06f, 0.03f, 0.4f, 0xFFFFFF, 0, 0, 0, false); break;
            case 7: k.Box(0, y + 0.03f, z - 0.005f, 0.72f, 0.24f, 0.05f, 0x1D1E24); foreach (int s in new[] { -1, 1 }) k.Ball(s * 0.16f, y + 0.03f, z + 0.02f, 0.19f, 0.11f, 0.04f, 0xFFFFFF, false); break;
            case 8: k.Tube(-0.15f, y, z, 0.26f, 0.05f, 0.26f, 0x17181C, 90); k.Box(0.05f, y + 0.12f, z - 0.02f, 0.72f, 0.035f, 0.03f, 0x17181C, 0, 0, -18, false); break;
            case 9: foreach (int s in new[] { -1, 1 }) { k.Ball(s * 0.16f, y + 0.02f, z, 0.28f, 0.28f, 0.14f, 0xFFFFFF); k.Ball(s * 0.16f + 0.04f, y - 0.03f * s, z + 0.06f, 0.11f, 0.11f, 0.07f, 0x101114, false); } break;
            case 10: foreach (int s in new[] { -1, 1 }) k.Box(0.17f, y - 0.03f, z - 0.005f, 0.3f, 0.09f, 0.03f, 0xE9B98B, 0, 0, s * 38); k.Box(0.17f, y - 0.03f, z + 0.015f, 0.09f, 0.09f, 0.02f, 0xF7D7B4, 0, 0, 38, false); break;
            case 11: foreach (int s in new[] { -1, 1 }) { foreach (int q in new[] { -1, 1 }) k.Ball(s * 0.165f + q * 0.055f, y + 0.05f, z, 0.15f, 0.15f, 0.07f, 0xF02F63); k.Box(s * 0.165f, y, z, 0.15f, 0.15f, 0.06f, 0xF02F63, 0, 0, 45); } k.Box(0, y + 0.03f, z - 0.01f, 0.1f, 0.03f, 0.03f, 0xB51C46, 0, 0, 0, false); break;
        }
    }

    /// Devuelve el color de las piernas, o -1 si quedan del color del jugador.
    static int Skin(Kit k, int n)
    {
        const float f = 0.372f; // frente de la tela
        void Shirt(int rgb, float h = 0.44f) => k.Box(0, 0.4f + h / 2 - 0.005f, 0, 0.885f, h, 0.735f, rgb);
        void Belt(int rgb, int buckle) { k.Box(0, 0.47f, 0, 0.9f, 0.08f, 0.75f, rgb, 0, 0, 0, false); k.Box(0, 0.47f, 0.38f, 0.14f, 0.1f, 0.02f, buckle, 0, 0, 0, false); }
        switch (n)
        {
            case 1: Shirt(0x23252E); k.Box(0, 0.67f, f, 0.26f, 0.34f, 0.02f, 0xF5F5F5, 0, 0, 0, false); foreach (int s in new[] { -1, 1 }) k.Box(s * 0.14f, 0.69f, f + 0.01f, 0.1f, 0.34f, 0.025f, 0x33363F, 0, 0, -s * 14, false); k.Box(0, 0.64f, f + 0.02f, 0.08f, 0.26f, 0.02f, 0xC5232E, 0, 0, 0, false); k.Box(0, 0.79f, f + 0.025f, 0.1f, 0.07f, 0.03f, 0xA01822, 0, 0, 45, false); return 0x23252E;
            case 2: Shirt(0xF6F8FA); k.Box(0, 0.62f, f, 0.03f, 0.4f, 0.015f, 0xB9C4CE, 0, 0, 0, false); k.Box(0.24f, 0.7f, f + 0.005f, 0.06f, 0.17f, 0.02f, 0xE23340, 0, 0, 0, false); k.Box(0.24f, 0.7f, f + 0.006f, 0.17f, 0.06f, 0.02f, 0xE23340, 0, 0, 0, false); foreach (int s in new[] { -1, 1 }) k.Box(s * 0.13f, 0.72f, f + 0.02f, 0.025f, 0.24f, 0.02f, 0x30343C, 0, 0, -s * 18, false); k.Tube(-0.08f, 0.57f, f + 0.03f, 0.1f, 0.03f, 0.1f, 0x8D99A6, 90, 0, 0, false); return 0x9CC7DA;
            case 3: Shirt(0x27407C); Belt(0x14161D, 0xD9DEE4); k.Ball(0.23f, 0.71f, f, 0.14f, 0.16f, 0.04f, 0xF3C536, false); k.Box(0, 0.68f, f, 0.07f, 0.3f, 0.02f, 0x121A33, 0, 0, 0, false); k.Box(-0.23f, 0.73f, f, 0.18f, 0.05f, 0.02f, 0xE8ECF1, 0, 0, 0, false); return 0x1B2C58;
            case 4: Shirt(0x1D2850); foreach (int s in new[] { -1, 1 }) { k.Box(s * 0.36f, 0.86f, 0, 0.2f, 0.05f, 0.4f, 0xF3C536); for (int i = 0; i < 3; i++) k.Ball(s * 0.1f, 0.54f + i * 0.12f, f, 0.06f, 0.06f, 0.04f, 0xF3C536, false); } k.Box(0, 0.44f, 0, 0.9f, 0.05f, 0.75f, 0xF3C536, 0, 0, 0, false); return 0xF0F2F5;
            case 5: Shirt(0x5E7040); foreach (var p in new[] { (-0.28f, 0.74f, 0.2f), (0.08f, 0.7f, 0.22f), (0.3f, 0.56f, 0.18f), (-0.14f, 0.54f, 0.24f) }) k.Box(p.Item1, p.Item2, f, p.Item3, 0.1f, 0.012f, p.Item1 > 0 ? 0x39492A : 0x8C8452, 0, 0, 12, false); Belt(0x2E2A1D, 0x9A8B4B); k.Box(0, 0.84f, 0, 0.91f, 0.03f, 0.76f, 0x39492A, 0, 0, 0, false); return 0x4D5D35;
            case 6: Shirt(0xE38A22, 0.34f); foreach (int s in new[] { -1, 1 }) { k.Box(s * 0.25f, 0.79f, f, 0.1f, 0.2f, 0.02f, 0xC97514, 0, 0, 0, false); k.Ball(s * 0.25f, 0.7f, f + 0.015f, 0.07f, 0.07f, 0.03f, 0xD9DEE4, false); } k.Box(0, 0.58f, f + 0.005f, 0.3f, 0.2f, 0.02f, 0xC97514, 0, 0, 0, false); k.Box(0.05f, 0.7f, f + 0.02f, 0.035f, 0.16f, 0.02f, 0x8D99A6, 0, 0, -14, false); return 0xE38A22;
            case 7: Shirt(0xFBFBF8); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) k.Ball(s * 0.12f, 0.52f + i * 0.12f, f, 0.05f, 0.05f, 0.03f, 0x2B2E36, false); k.Box(0, 0.83f, 0, 0.9f, 0.07f, 0.75f, 0xD62431, 0, 0, 0, false); k.Box(0.03f, 0.75f, f + 0.01f, 0.1f, 0.13f, 0.02f, 0xD62431, 0, 0, 20, false); return 0x3A3D46;
            case 8: for (int i = 0; i < 4; i++) k.Box(0, 0.45f + i * 0.11f, 0, 0.885f, 0.111f, 0.735f, i % 2 == 0 ? 0xF0F0EC : 0x23252B); k.Box(0.2f, 0.67f, f, 0.22f, 0.09f, 0.02f, 0xFFFFFF, 0, 0, 0, false); k.Box(0.2f, 0.67f, f + 0.01f, 0.16f, 0.03f, 0.015f, 0x23252B, 0, 0, 0, false); return 0x23252B;
            case 9: Shirt(0x2450C8); Belt(0xF3C536, 0xD62431); k.Box(0, 0.7f, f, 0.24f, 0.24f, 0.02f, 0xF3C536, 0, 0, 45, false); k.Box(0, 0.7f, f + 0.01f, 0.14f, 0.14f, 0.02f, 0xD62431, 0, 0, 45, false); k.Box(0, 0.74f, -0.68f, 0.86f, 1.0f, 0.04f, 0xD62431, 9); k.Box(0, 1.22f, -0.48f, 0.8f, 0.06f, 0.36f, 0xD62431, 0, 0, 0, false); return 0xD62431;
            case 10: Shirt(0x1FA7A0); foreach (var p in new[] { (-0.28f, 0.72f), (-0.06f, 0.55f), (0.22f, 0.75f), (0.31f, 0.52f), (-0.33f, 0.5f) }) { k.Ball(p.Item1, p.Item2, f, 0.15f, 0.15f, 0.02f, 0xFF8A3C, false); k.Ball(p.Item1, p.Item2, f + 0.008f, 0.06f, 0.06f, 0.02f, 0xFFF07A, false); } k.Box(0, 0.64f, f, 0.02f, 0.4f, 0.02f, 0xF5F5F5, 0, 0, 0, false); return 0xE7D9A8;
            case 11: Shirt(0x17181D); k.Box(0, 0.63f, f, 0.06f, 0.38f, 0.02f, 0xF2F0E6, 0, 0, 0, false); for (int i = 0; i < 3; i++) k.Box(0, 0.76f - i * 0.1f, f + 0.005f, 0.5f - i * 0.08f, 0.04f, 0.02f, 0xF2F0E6, 0, 0, 0, false); k.Box(0, 0.45f, f, 0.34f, 0.06f, 0.02f, 0xF2F0E6, 0, 0, 0, false); return 0x17181D;
            case 12: Shirt(0xCE2230); k.Box(0, 0.43f, 0, 0.92f, 0.08f, 0.77f, 0xFFFFFF, 0, 0, 0, false); k.Box(0, 0.66f, f, 0.12f, 0.38f, 0.03f, 0xFFFFFF, 0, 0, 0, false); k.Box(0, 0.55f, 0, 0.9f, 0.07f, 0.75f, 0x1B1C21, 0, 0, 0, false); k.Box(0, 0.55f, 0.39f, 0.15f, 0.11f, 0.02f, 0xF3C536, 0, 0, 0, false); return 0xCE2230;
            case 13: Shirt(0xE9EEF2); k.Box(0, 0.64f, f, 0.36f, 0.22f, 0.04f, 0x5B6774, 0, 0, 0, false); for (int i = 0; i < 3; i++) k.Ball(-0.11f + i * 0.11f, 0.68f, f + 0.03f, 0.06f, 0.06f, 0.03f, new[] { 0xE23340, 0xF3C536, 0x3BC45A }[i], false); k.Box(0, 0.59f, f + 0.025f, 0.26f, 0.04f, 0.01f, 0x8FE3FF, 0, 0, 0, false); k.Ring(0, 0.84f, 0, 0.98f, 1.2f, 0.84f, 0xC3CDD6); Belt(0xC3CDD6, 0xF08A24); return 0xDDE4EA;
        }
        return -1;
    }

    // ------------------------------------------------------------ mascotas
    /// La mascota mira a +Z y apoya los pies en y = 0.
    public static void BuildPet(Transform at, int n, Look owner, bool outline, float shade = 1)
    {
        var k = new Kit { at = at, outline = outline, shade = shade }; Color32 c = Palette.Get(owner.color); int mine = c.r << 16 | c.g << 8 | c.b, dark = (c.r * 3 / 4) << 16 | (c.g * 3 / 4) << 8 | c.b * 3 / 4;
        void Eyes(float y, float z, float gap, float size) { foreach (int s in new[] { -1, 1 }) k.Ball(s * gap, y, z, size, size, size * 0.6f, 0x111216, false); }
        switch (n)
        {
            case 1: k.Box(0, 0.33f, 0, 0.34f, 0.4f, 0.28f, mine); k.Box(0, 0.32f, -0.18f, 0.24f, 0.24f, 0.1f, dark); k.Box(0, 0.4f, 0.16f, 0.25f, 0.14f, 0.07f, 0x86C8F0); foreach (int s in new[] { -1, 1 }) k.Box(s * 0.1f, 0.07f, 0, 0.14f, 0.15f, 0.15f, mine); break;
            case 2: k.Box(0, 0.28f, -0.05f, 0.24f, 0.22f, 0.44f, 0xB97A43); k.Box(0, 0.44f, 0.22f, 0.26f, 0.24f, 0.22f, 0xC98B50); k.Box(0, 0.38f, 0.37f, 0.14f, 0.1f, 0.12f, 0xF1DDC2); k.Ball(0, 0.42f, 0.43f, 0.06f, 0.05f, 0.04f, 0x18191D, false); Eyes(0.49f, 0.335f, 0.07f, 0.05f); foreach (int s in new[] { -1, 1 }) { k.Box(s * 0.15f, 0.43f, 0.2f, 0.05f, 0.2f, 0.12f, 0x7A4B25); k.Box(s * 0.08f, 0.09f, 0.1f, 0.08f, 0.18f, 0.08f, 0xB97A43); k.Box(s * 0.08f, 0.09f, -0.21f, 0.08f, 0.18f, 0.08f, 0xB97A43); } k.Box(0, 0.42f, -0.3f, 0.06f, 0.2f, 0.06f, 0x7A4B25, -35); k.Box(0, 0.32f, 0.14f, 0.27f, 0.04f, 0.2f, 0xD62431, 20, 0, 0, false); break;
            case 3: k.Box(0, 0.25f, -0.05f, 0.2f, 0.18f, 0.4f, 0x3A3D46); k.Ball(0, 0.4f, 0.2f, 0.29f, 0.26f, 0.26f, 0x3A3D46); foreach (int s in new[] { -1, 1 }) { k.Cone(s * 0.09f, 0.55f, 0.19f, 0.11f, 0.14f, 0.07f, 0x3A3D46); k.Ball(s * 0.07f, 0.43f, 0.31f, 0.07f, 0.08f, 0.04f, 0x7CF07A, false); k.Box(s * 0.07f, 0.08f, 0.1f, 0.06f, 0.16f, 0.06f, 0x3A3D46); k.Box(s * 0.07f, 0.08f, -0.19f, 0.06f, 0.16f, 0.06f, 0x3A3D46); } k.Ball(0, 0.375f, 0.33f, 0.04f, 0.03f, 0.03f, 0xF59AB4, false); k.Box(0, 0.42f, -0.27f, 0.05f, 0.32f, 0.05f, 0x3A3D46, -20); break;
            case 4: k.Box(0, 0.3f, 0, 0.36f, 0.26f, 0.28f, 0x9AA6B2); k.Box(0, 0.54f, 0, 0.28f, 0.2f, 0.24f, 0xB8C3CD); k.Box(0, 0.54f, 0.12f, 0.22f, 0.12f, 0.02f, 0x10202A, 0, 0, 0, false); foreach (int s in new[] { -1, 1 }) { k.Ball(s * 0.055f, 0.54f, 0.135f, 0.05f, 0.05f, 0.02f, 0x53F0E0, false); k.Tube(s * 0.17f, 0.1f, 0, 0.2f, 0.08f, 0.2f, 0x2B2E36, 0, 0, 90); } k.Tube(0, 0.71f, 0, 0.025f, 0.14f, 0.025f, 0x5B6774); k.Ball(0, 0.79f, 0, 0.07f, 0.07f, 0.07f, 0xF03040); break;
            case 5: k.Ball(0, 0.17f, 0, 0.48f, 0.4f, 0.44f, 0x63DB57); k.Ball(0.1f, 0.3f, 0.06f, 0.12f, 0.06f, 0.08f, 0xC8FFC0, false); Eyes(0.22f, 0.2f, 0.09f, 0.07f); k.Box(0, 0.13f, 0.215f, 0.1f, 0.02f, 0.02f, 0x1D5A1B, 0, 0, 0, false); break;
            case 6: k.Ball(0, 0.68f, 0, 0.56f, 0.15f, 0.56f, 0x8D99A6); k.Ball(0, 0.76f, 0, 0.28f, 0.26f, 0.28f, 0x8FE3FF); k.Ball(0, 0.76f, 0.03f, 0.13f, 0.17f, 0.13f, 0x63DB57, false); for (int i = 0; i < 6; i++) k.Ball(Mathf.Sin(i * 1.047f) * 0.22f, 0.65f, Mathf.Cos(i * 1.047f) * 0.22f, 0.06f, 0.05f, 0.06f, i % 2 == 0 ? 0xF3C536 : 0xF0508F, false); break;
            case 7: k.Ball(0, 0.19f, -0.02f, 0.28f, 0.24f, 0.4f, 0xFFD93C); k.Ball(0, 0.39f, 0.13f, 0.22f, 0.22f, 0.22f, 0xFFD93C); k.Box(0, 0.37f, 0.26f, 0.12f, 0.04f, 0.1f, 0xF08A24); Eyes(0.42f, 0.22f, 0.06f, 0.045f); foreach (int s in new[] { -1, 1 }) { k.Ball(s * 0.14f, 0.21f, -0.03f, 0.06f, 0.14f, 0.24f, 0xF2C420); k.Box(s * 0.06f, 0.03f, 0.03f, 0.07f, 0.05f, 0.12f, 0xF08A24); } break;
            case 8: k.Ball(0, 0.2f, 0, 0.36f, 0.34f, 0.4f, 0xE9B46B); k.Ball(0, 0.16f, 0.07f, 0.26f, 0.24f, 0.3f, 0xFFF3DF, false); foreach (int s in new[] { -1, 1 }) { k.Ball(s * 0.12f, 0.37f, 0.02f, 0.11f, 0.11f, 0.06f, 0xD99A4C); k.Ball(s * 0.1f, 0.19f, 0.18f, 0.1f, 0.08f, 0.06f, 0xFFB9A0, false); k.Box(s * 0.08f, 0.03f, 0.06f, 0.07f, 0.06f, 0.1f, 0xF0A890); } k.Ball(0, 0.25f, 0.21f, 0.05f, 0.04f, 0.04f, 0xE0607A, false); Eyes(0.29f, 0.175f, 0.07f, 0.05f); break;
        }
    }

    // ------------------------------------------------------------ placas de la votación
    public static Sprite Plate(int n) => Art.Get("placa_" + n, 300, 84, p =>
    {
        const float w = 300, h = 84; Color C(int rgb, float a = 1) => Paint.C(rgb, a); var r = new System.Random(n * 7 + 3); float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
        void Base(Tone t) => p.Box(w / 2, h / 2, w, h, 12, t);
        switch (n)
        {
            case 1: Base(Tone.H(C(0x1B1450), C(0x5A2C8C))); p.Glow(220, 50, 70, C(0xE060D0, 0.45f), true); for (int i = 0; i < 70; i++) { float s = R(0.6f, 1.8f); p.Oval(R(6, 294), R(6, 78), s, s, C(0xFFFFFF, R(0.4f, 1))); } p.Oval(262, 26, 15, 15, Tone.Ball(C(0xF0A050)), 2); break;
            case 2: Base(C(0xF2B01E)); for (int i = -1; i < 12; i++) foreach (float y in new[] { 7f, 77f }) p.Poly(C(0x1B1B1F), 0, false, false, i * 28, y - 7, i * 28 + 14, y - 7, i * 28 + 24, y + 7, i * 28 + 10, y + 7); break;
            case 3: Base(Tone.V(C(0xB47A42), C(0x8E5A2B))); for (int i = 1; i < 4; i++) p.Box(w / 2, i * 21, w, 2, 0, C(0x5A3616)); for (int i = 0; i < 22; i++) p.Box(R(10, 290), R(4, 80), R(16, 50), 1.5f, 0, C(0x6D431E, 0.6f)); break;
            case 4: Base(Tone.V(C(0x2A0B0B), C(0x7A1410))); foreach (var q in new[] { (0xE8431A, 46f), (0xFF9A1E, 32f), (0xFFE04A, 17f) }) { var f = new List<float> { 0, 0 }; for (int i = 0; i <= 15; i++) { f.Add(i * 20); f.Add(i % 2 == 0 ? q.Item2 * 0.4f : q.Item2 * R(0.8f, 1.25f)); } f.Add(300); f.Add(0); p.Poly(C(q.Item1), 0, false, false, f.ToArray()); } break;
            case 5: { int[] c = { 0xE8404A, 0xF59A2E, 0xF7E04A, 0x52C85A, 0x3F8FE8, 0x8A50D8 }; Base(new Tone((u, v, x, y) => C(c[Mathf.Clamp((int)((1 - v) * 6), 0, 5)]))); break; }
            case 6: Base(Tone.V(C(0xDDF6FF), C(0x7FC7EC))); for (int i = 0; i < 12; i++) { float x = R(0, 290), y = R(0, 70), s = R(12, 34); p.Poly(C(0xFFFFFF, 0.35f), 0, false, false, x, y, x + s, y + s * 0.3f, x + s * 0.6f, y + s); } for (int i = 0; i < 13; i++) { float x = 12 + i * 23, s = R(10, 26); p.Poly(C(0xFFFFFF), 0, false, false, x - 9, 84, x + 9, 84, x, 84 - s); } break;
            case 7: Base(C(0x6B7B45)); for (int i = 0; i < 26; i++) p.Oval(R(0, 300), R(0, 84), R(12, 30), R(7, 16), C(new[] { 0x3F4E2A, 0x8C8452, 0x2F3A20 }[i % 3])); break;
            case 8: Base(Tone.V(C(0xFFE89A), C(0xD79A1E))); p.Poly(C(0xFFFFFF, 0.45f), 0, false, false, 60, 0, 100, 0, 150, 84, 110, 84); p.Poly(C(0xFFFFFF, 0.35f), 0, false, false, 120, 0, 132, 0, 182, 84, 170, 84); p.Box(w / 2, 5, w, 5, 0, C(0xA86F0C)); p.Box(w / 2, 79, w, 5, 0, C(0xFFF6C8)); break;
            case 9: Base(Tone.V(C(0xFFC4DC), C(0xF58AB4))); for (int i = 0; i < 12; i++) { float x = 14 + i * 25, y = i % 2 == 0 ? 24 : 60; Color c = C(i % 3 == 0 ? 0xFFFFFF : 0xE8356E); p.Oval(x - 4, y + 3, 5, 5, c); p.Oval(x + 4, y + 3, 5, 5, c); p.Poly(c, 0, false, false, x - 9, y + 2, x + 9, y + 2, x, y - 10); } break;
            default: Base(C(0xF2F7FC)); break;
        }
    });
}

/// Mascota que sigue a su dueño. Si él muere, se queda junto al cuerpo.
public class Pet : MonoBehaviour
{
    public int kind { get; private set; } Look look; Transform model; float hop, speed;
    public static Pet Make(Transform parent, Look look, Vector3 at)
    {
        var g = new GameObject("Mascota"); g.transform.SetParent(parent, false); g.transform.position = at; var p = g.AddComponent<Pet>(); p.kind = look.pet; p.look = look;
        p.model = new GameObject("Modelo").transform; p.model.SetParent(g.transform, false); Cosmetics.BuildPet(p.model, look.pet, look, false); Stage.Merge(p.model, 1); return p;
    }
    public bool Same(Look l) => l.pet == look.pet && l.color == look.color;
    public void Follow(Vector3 owner, float yaw, bool follow)
    {
        bool onPad = Session.I.phase == Phase.Playing && owner.y > 0.2f; // mientras el dueño se escanea, espera junto al círculo
        Vector3 goal = owner + Quaternion.Euler(0, yaw, 0) * (onPad ? new Vector3(1.75f, 0, 1.1f) : new Vector3(0.75f, 0, -0.45f)), d = goal - transform.position; float far = new Vector2(d.x, d.z).magnitude;
        if (far > 7 && follow) { transform.position = goal; far = 0; }
        bool walk = follow && far > 0.3f; speed = Mathf.MoveTowards(speed, walk ? Mathf.Clamp(far * 3.2f, 1, 9) : 0, Time.deltaTime * 24);
        if (walk && far > 0.001f) { Vector3 flat = new Vector3(d.x, 0, d.z) / far; transform.position += flat * Mathf.Min(far, speed * Time.deltaTime); transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1 - Mathf.Exp(-10 * Time.deltaTime)); }
        // En la nave hay escalones; en el mapa el suelo siempre es plano.
        Vector3 p = transform.position; float ground = 0.02f; if (Session.I.phase == Phase.Lobby && Physics.Raycast(new Vector3(p.x, owner.y + 0.9f, p.z), Vector3.down, out RaycastHit h, 2, 1)) ground = Mathf.Min(h.point.y, owner.y + 0.3f); p.y = Mathf.Lerp(p.y, ground, 1 - Mathf.Exp(-16 * Time.deltaTime)); transform.position = p; hop += speed * Time.deltaTime * 2.6f;
        float k = Mathf.Clamp01(speed / 2); model.localPosition = new Vector3(0, kind == 6 ? 0.1f * Mathf.Sin(Time.time * 2.4f) : Mathf.Abs(Mathf.Sin(hop)) * 0.13f * k, 0);
        if (kind == 5) { float q = 1 + 0.07f * Mathf.Sin(Time.time * 4 + hop * 2); model.localScale = new Vector3(q, 2 - q, q); } else if (kind == 6) model.localRotation = Quaternion.Euler(8 * k, Time.time * 60 % 360, 0); else model.localRotation = Quaternion.Euler(0, 0, 6 * k * Mathf.Sin(hop));
    }
}
