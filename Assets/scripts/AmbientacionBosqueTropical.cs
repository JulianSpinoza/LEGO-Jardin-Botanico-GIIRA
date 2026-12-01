using System;
using System.Collections.Generic;
using BrickTerrain;
using UnityEngine;

public sealed class AmbientacionBosqueTropical : MonoBehaviour
{
    // Bosque de ladrillos con vegetación en estratos y piedra cálida en los senderos.
    private static readonly Color32[] Paleta =
    {
        new(98, 64, 44, 255), new(133, 91, 57, 255), new(29, 90, 61, 255),
        new(58, 130, 74, 255), new(109, 164, 82, 255), new(86, 115, 103, 255),
        new(153, 130, 91, 255), new(224, 111, 119, 255), new(255, 196, 85, 255),
        new(137, 134, 203, 255), new(250, 229, 166, 255),
        new(31, 123, 150, 255), new(44, 163, 170, 255), new(129, 221, 214, 255)
    };
    private readonly List<Mesh> mallas = new();
    private Material[] materiales;
    private const int LadoTerreno = 200;
    private const float NivelLocalAgua = 1.45f;
    private static readonly Vector2Int[] Vecinos =
    {
        Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
    };
    private bool[,] zonasConAgua;
    private Transform terreno;
    private Vector3 llegada;
    private IReadOnlyList<Vector2> rutas;
    private readonly List<Vector3> copas = new();
    public float SuperficieAgua => terreno.TransformPoint(new Vector3(0, NivelLocalAgua, 0)).y;

    public void Construir(Transform sueloDelNivel, Func<float, float, Vector3> suelo, IReadOnlyList<Vector2> senderos)
    {
        terreno = sueloDelNivel;
        llegada = suelo(0f, 0f);
        rutas = senderos;
        ConstruirAgua(llegada, senderos);
        var azar = new System.Random(182);
        for (int ladoX = -1; ladoX <= 1; ladoX += 2)
            for (int ladoZ = -1; ladoZ <= 1; ladoZ += 2)
            {
                var malla = new BrickMeshBuilder();
                for (int x = 5; x < 37; x += 6)
                    for (int z = 5; z < 37; z += 6)
                    {
                        var punto = new Vector2(ladoX * x + Variar(azar, -1.4f, 1.4f),
                            ladoZ * z + Variar(azar, -1.4f, 1.4f));
                        if (!PuedeDecorar(punto, senderos, margen: 3.8f)) continue;
                        Vector3 origen = suelo(punto.x, punto.y);
                        if (HayAgua(origen)) continue;
                        float dirección = Variar(azar, 0f, 360f);
                        if (azar.Next(3) == 0)
                        {
                            Palma(malla, origen, Variar(azar, 3.3f, 4.7f), dirección);
                            copas.Add(origen);
                        }
                        else if (azar.Next(3) != 0)
                        {
                            Árbol(malla, origen, Variar(azar, 2.25f, 3.55f), dirección);
                            copas.Add(origen);
                        }
                        else
                            Roca(malla, origen, dirección);

                        for (int i = 0; i < 3; i++)
                        {
                            Vector2 desplazamiento = Quaternion.Euler(0, 0, dirección + i * 120f) *
                                Vector2.right * Variar(azar, 1.35f, 2.55f);
                            Vector2 detalle = punto + desplazamiento;
                            if (!PuedeDecorar(detalle, senderos, margen: 1.9f)) continue;
                            Vector3 posición = suelo(detalle.x, detalle.y);
                            if (HayAgua(posición)) continue;
                            if (i == 0) Helecho(malla, posición, Variar(azar, .66f, 1.12f), dirección);
                            else Flores(malla, posición, dirección + i * 60f, 7 + azar.Next(3));
                        }
                    }
                GuardarMalla("Arboleda", malla);
            }

        var caminos = new BrickMeshBuilder();
        foreach (Vector2 fin in senderos)
        {
            Vector2 rumbo = fin.normalized;
            Vector2 orilla = new(-rumbo.y, rumbo.x);
            float giro = Mathf.Atan2(rumbo.x, rumbo.y) * Mathf.Rad2Deg;
            for (float avance = 4.8f; avance < fin.magnitude - .65f; avance += .89f)
            {
                Vector2 pisada = rumbo * avance;
                for (int lado = -1; lado <= 1; lado += 2)
                {
                    Vector2 borde = pisada + orilla * lado * (.73f + Variar(azar, -.075f, .075f));
                    Vector3 baseBorde = suelo(borde.x, borde.y);
                    Ladrillo(caminos, baseBorde + Vector3.up * .027f, new Vector3(.24f, .065f, .79f),
                        Quaternion.Euler(0, giro, 0), 6);
                    if (azar.Next(7) == 0)
                    {
                        Vector2 jardín = pisada + orilla * lado * 1.45f;
                        Flores(caminos, suelo(jardín.x, jardín.y), giro, 7 + azar.Next(3));
                    }
                }
            }
        }

        // Los pedestales enmarcan la llegada y dejan libre la vista hacia la puerta.
        foreach (float lado in new[] { -1f, 1f })
        {
            Vector3 baseFarol = suelo(lado * 3f, 4.2f);
            Farol(caminos, baseFarol);
            Vector3 jardín = suelo(lado * 3.75f, 7.2f);
            Helecho(caminos, jardín, 1.15f, lado * 32f);
            Flores(caminos, suelo(lado * 3.95f, 4.55f), 55f, 7);
            Flores(caminos, suelo(lado * 3.25f, 8.1f), 110f, 8);
        }
        ConstruirReferencias(caminos, suelo);
        GuardarMalla("Bordes de sendero y llegada", caminos);
    }

    private void ConstruirAgua(Vector3 llegada, IReadOnlyList<Vector2> senderos)
    {
        var bajas = new bool[LadoTerreno, LadoTerreno];
        var detectadas = new bool[LadoTerreno, LadoTerreno];
        zonasConAgua = new bool[LadoTerreno, LadoTerreno];
        foreach (var colision in terreno.GetComponentsInChildren<MeshCollider>())
        {
            Mesh malla = colision.sharedMesh;
            if (!malla || !malla.name.StartsWith("BrickCollider_", StringComparison.Ordinal)) continue;
            var vertices = malla.vertices;
            var indices = malla.triangles;
            Matrix4x4 aTerreno = terreno.worldToLocalMatrix * colision.transform.localToWorldMatrix;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = aTerreno.MultiplyPoint3x4(vertices[indices[i]]);
                Vector3 b = aTerreno.MultiplyPoint3x4(vertices[indices[i + 1]]);
                Vector3 c = aTerreno.MultiplyPoint3x4(vertices[indices[i + 2]]);
                if (Vector3.Cross(b - a, c - a).y <= .0001f || a.y >= NivelLocalAgua) continue;
                Vector3 centro = (a + b + c) / 3f;
                var celda = new Vector2Int(Mathf.FloorToInt(centro.x), Mathf.FloorToInt(centro.z));
                if (!DentroDelTerreno(celda) || bajas[celda.x, celda.y]) continue;
                Vector3 mundo = terreno.TransformPoint(centro) - llegada;
                bajas[celda.x, celda.y] = PuedeDecorar(new Vector2(mundo.x, mundo.z), senderos, margen: 2f, paraAgua: true);
            }
        }

        var pendientes = new Queue<Vector2Int>();
        var charca = new List<Vector2Int>();
        var agua = new BrickMeshBuilder();
        for (int x = 0; x < LadoTerreno; x++)
            for (int z = 0; z < LadoTerreno; z++)
            {
                if (!bajas[x, z] || detectadas[x, z]) continue;
                pendientes.Enqueue(new Vector2Int(x, z));
                detectadas[x, z] = true;
                charca.Clear();
                while (pendientes.Count > 0)
                {
                    Vector2Int celda = pendientes.Dequeue();
                    charca.Add(celda);
                    foreach (Vector2Int dirección in Vecinos)
                    {
                        Vector2Int vecina = celda + dirección;
                        if (!DentroDelTerreno(vecina) || !bajas[vecina.x, vecina.y] || detectadas[vecina.x, vecina.y]) continue;
                        detectadas[vecina.x, vecina.y] = true;
                        pendientes.Enqueue(vecina);
                    }
                }
                if (charca.Count < 12) continue;
                foreach (Vector2Int celda in charca)
                {
                    zonasConAgua[celda.x, celda.y] = true;
                    AñadirSuperficieDeAgua(agua, celda, bajas);
                }
            }
        GuardarMalla("Agua de las depresiones", agua);
    }

    private void AñadirSuperficieDeAgua(BrickMeshBuilder agua, Vector2Int celda, bool[,] bajas)
    {
        int x = celda.x, z = celda.y;
        Vector3 a = terreno.TransformPoint(new Vector3(x, NivelLocalAgua, z));
        Vector3 b = terreno.TransformPoint(new Vector3(x, NivelLocalAgua, z + 1));
        Vector3 c = terreno.TransformPoint(new Vector3(x + 1, NivelLocalAgua, z + 1));
        Vector3 d = terreno.TransformPoint(new Vector3(x + 1, NivelLocalAgua, z));
        bool orilla = false;
        foreach (Vector2Int vecino in Vecinos)
        {
            Vector2Int otra = celda + vecino;
            if (!DentroDelTerreno(otra) || !bajas[otra.x, otra.y]) orilla = true;
        }
        agua.AddQuadRaw(a, b, c, d, Vector3.up, orilla ? 12 : 11);
        if (!orilla && (x * 3 + z * 7) % 47 == 0)
        {
            Vector3 centro = (a + c) * .5f + Vector3.up * .007f;
            Vector3 largo = (d - a) * .31f;
            Vector3 ancho = (b - a) * .055f;
            agua.AddQuadRaw(centro - largo - ancho, centro - largo + ancho, centro + largo + ancho,
                centro + largo - ancho, Vector3.up, 13);
        }
    }

    private static bool DentroDelTerreno(Vector2Int celda) =>
        celda.x >= 0 && celda.x < LadoTerreno && celda.y >= 0 && celda.y < LadoTerreno;

    public bool HayAgua(Vector3 punto)
    {
        Vector3 local = terreno.InverseTransformPoint(punto);
        var celda = new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.z));
        return DentroDelTerreno(celda) && zonasConAgua[celda.x, celda.y];
    }

    public bool BuscarAguaCercana(Vector3 origen, out Vector3 vecina)
    {
        Vector3 local = terreno.InverseTransformPoint(origen);
        var celda = new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.z));
        float mejor = 144f;
        bool encontrada = false;
        vecina = origen;
        // Una muestra cada 80 cm basta para colocar el sonido sin revisar todas las celdas cada cuadro.
        for (int x = -28; x <= 28; x += 2)
            for (int z = -28; z <= 28; z += 2)
            {
                var candidata = new Vector2Int(celda.x + x, celda.y + z);
                if (!DentroDelTerreno(candidata) || !zonasConAgua[candidata.x, candidata.y]) continue;
                Vector3 punto = terreno.TransformPoint(new Vector3(candidata.x + .5f, NivelLocalAgua, candidata.y + .5f));
                float distancia = (punto - origen).sqrMagnitude;
                if (distancia >= mejor) continue;
                mejor = distancia;
                vecina = punto;
                encontrada = true;
            }
        return encontrada;
    }

    public Vector3 ArbolCercano(Vector3 origen)
    {
        Vector3 resultado = origen + Vector3.up * 20f;
        float mejor = float.PositiveInfinity;
        foreach (Vector3 copa in copas)
        {
            float distancia = (copa - origen).sqrMagnitude;
            if (distancia >= mejor) continue;
            mejor = distancia;
            resultado = copa + Vector3.up * 2.1f;
        }
        return resultado;
    }

    public bool SobreSendero(Vector3 posición)
    {
        Vector3 delta = posición - llegada;
        var punto = new Vector2(delta.x, delta.z);
        foreach (Vector2 fin in rutas)
        {
            float avance = Vector2.Dot(punto, fin) / fin.sqrMagnitude;
            if (avance <= 0f || avance >= 1f) continue;
            if ((punto - fin * avance).sqrMagnitude < .83f * .83f) return true;
        }
        return false;
    }

    private void ConstruirReferencias(BrickMeshBuilder malla, Func<float, float, Vector3> piso)
    {
        Vector3 palmera = piso(-8.35f, -27.4f);
        if (HayAgua(palmera)) palmera = piso(-7.9f, -24.5f);
        Palma(malla, palmera, 5.8f, -25f);
        copas.Add(palmera);

        // Un balcón al lado del cofre señala el extremo del sendero azul.
        Vector3 mirador = piso(34.8f, 15.5f);
        float sueloMirador = mirador.y;
        foreach (float dx in new[] { -1.2f, 1.2f })
            foreach (float dz in new[] { -1.2f, 1.2f })
                mirador.y = Mathf.Max(mirador.y, piso(34.8f + dx, 15.5f + dz).y);
        var baseMirador = new GameObject("Piso del mirador", typeof(BoxCollider));
        baseMirador.transform.SetParent(transform, false);
        float grosor = mirador.y - sueloMirador + .26f;
        baseMirador.transform.position = mirador + Vector3.up * (.2f - grosor / 2f);
        baseMirador.GetComponent<BoxCollider>().size = new Vector3(2.65f, grosor, 2.65f);
        for (int i = 0; i < 4; i++)
        {
            Vector3 esquina = mirador + new Vector3((i % 2 - .5f) * 2.1f, .83f, (i / 2 - .5f) * 2.1f);
            Ladrillo(malla, esquina, new Vector3(.22f, 1.75f, .22f), Quaternion.identity, i == 3 ? 6 : 1);
        }
        Ladrillo(malla, mirador + Vector3.up * 1.82f, new Vector3(2.85f, .23f, 2.85f), Quaternion.identity, 2);
        Ladrillo(malla, baseMirador.transform.position, new Vector3(2.65f, grosor, 2.65f), Quaternion.identity, 6);
        Ladrillo(malla, mirador + new Vector3(0, .47f, 1f), new Vector3(2.1f, .22f, .34f), Quaternion.identity, 1);

        // Busca dos orillas firmes para que el tronco sea un cruce que se pueda usar.
        for (int z = 5; z <= 23; z++)
            for (int x = -20; x < -5; x++)
            {
                Vector3 a = piso(x, z);
                Vector3 b = piso(x + 3.6f, z);
                if (HayAgua(a) || HayAgua(b) || Mathf.Abs(a.y - b.y) > .65f ||
                    !HayAgua((a + b) / 2f) || !HayAgua(Vector3.Lerp(a, b, .33f))) continue;
                Vector3 centro = (a + b) * .5f;
                centro.y = Mathf.Max(a.y, b.y) + .02f;
                const float longitud = 4.1f;
                Ladrillo(malla, centro, new Vector3(longitud, .48f, .98f), Quaternion.Euler(23f, 0, 0), 0);
                for (int tramo = 0; tramo < 8; tramo++)
                {
                    Vector3 tabla = centro + new Vector3((tramo - 3.5f) * .5f, .24f, 0);
                    Ladrillo(malla, tabla, new Vector3(.51f, .12f, .78f), Quaternion.identity, 1);
                }
                var cruce = new GameObject("Cruce del tronco", typeof(BoxCollider));
                cruce.transform.SetParent(transform, false);
                cruce.transform.position = centro + Vector3.up * .115f;
                cruce.GetComponent<BoxCollider>().size = new Vector3(longitud, .37f, .8f);
                return;
            }
    }

    private static bool PuedeDecorar(Vector2 punto, IReadOnlyList<Vector2> senderos, float margen, bool paraAgua = false)
    {
        if (Mathf.Abs(punto.x) > 38f || Mathf.Abs(punto.y) > 38f) return false;
        // Claro de llegada y patios de los tres retos.
        float finalClaro = paraAgua ? 6.65f : 12f;
        if (Mathf.Abs(punto.x) < 6f && punto.y > -4f && punto.y < finalClaro) return false;
        // Detrás del umbral se conserva solo el paso central hasta el pedestal.
        if (paraAgua && Mathf.Abs(punto.x) < 1.25f && punto.y >= finalClaro && punto.y < 10.5f) return false;
        if (punto.x > 24f && punto.y > -.5f && punto.y < 19.5f) return false;
        if (paraAgua)
        {
            // El agua llega a las bases; el tramo hacia el modelo y los accesos quedan secos.
            bool accesoMosaico = Mathf.Abs(punto.x) < 1.6f && punto.y >= -24.1f && punto.y < -21.5f;
            bool pasoAlModelo = punto.x >= 4.9f && punto.x < 8.9f && punto.y > -29.1f && punto.y < -24.1f;
            bool accesoCauce = punto.x >= -23.7f && punto.x < -20f && Mathf.Abs(punto.y - 8f) < 1.6f;
            if (accesoMosaico || pasoAlModelo || accesoCauce) return false;
        }
        else
        {
            if (punto.x < -20f && punto.y > -.7f && punto.y < 16.6f) return false;
            if (punto.x > -7.5f && punto.x < 11f && punto.y < -21.5f) return false;
        }

        foreach (Vector2 fin in senderos)
        {
            float avance = Mathf.Clamp01(Vector2.Dot(punto, fin) / fin.sqrMagnitude);
            if ((fin * avance - punto).sqrMagnitude < margen * margen) return false;
        }
        return true;
    }

    private static void Palma(BrickMeshBuilder malla, Vector3 pie, float altura, float giro)
    {
        Quaternion rotación = Quaternion.Euler(0f, giro, 0f);
        const int tramos = 6;
        for (int i = 0; i < tramos; i++)
        {
            float nivel = (i + .5f) / tramos;
            Vector3 centro = pie + Vector3.up * (altura * nivel) + rotación * Vector3.right * (.62f * nivel * nivel);
            float lado = Mathf.Lerp(.62f, .35f, nivel);
            Ladrillo(malla, centro, new Vector3(lado, altura / tramos + .055f, lado),
                rotación * Quaternion.Euler(0, i * 5f, -nivel * 11f), i % 2);
        }
        Vector3 copa = pie + Vector3.up * altura + rotación * Vector3.right * .62f;
        for (int rama = 0; rama < 7; rama++)
        {
            Quaternion eje = Quaternion.Euler(0, giro + rama * (360f / 7f), 0);
            for (int hoja = 0; hoja < 4; hoja++)
            {
                float caída = hoja < 2 ? .11f * hoja : .11f - .16f * (hoja - 1);
                Vector3 posición = copa + eje * Vector3.forward * (.26f + hoja * .42f) + Vector3.up * caída;
                Ladrillo(malla, posición, new Vector3(.54f - .085f * hoja, .15f, .57f),
                    eje * Quaternion.Euler(hoja < 2 ? -13f : 24f, 0, 0), hoja % 2 == 0 ? 3 : 4);
            }
        }
    }

    private static void Árbol(BrickMeshBuilder malla, Vector3 pie, float altura, float giro)
    {
        Quaternion rotación = Quaternion.Euler(0, giro, 0);
        Ladrillo(malla, pie + Vector3.up * (altura / 2f), new Vector3(.57f, altura, .58f), rotación, 0);
        for (int lado = 0; lado < 4; lado++)
        {
            Quaternion eje = Quaternion.Euler(0, giro + lado * 90f, 0);
            Ladrillo(malla, pie + Vector3.up * .14f + eje * Vector3.right * .35f,
                new Vector3(.73f, .34f, .29f), eje, 1);
            Vector3 rama = pie + Vector3.up * (altura - .15f + .15f * (lado % 2)) + eje * Vector3.forward * .62f;
            Ladrillo(malla, rama, new Vector3(1.05f, .66f, 1.52f), eje, 2);
            Ladrillo(malla, rama + Vector3.up * .42f, new Vector3(.92f, .3f, 1.27f), eje, 3);
        }
        Ladrillo(malla, pie + Vector3.up * (altura + .76f), new Vector3(1.25f, .55f, 1.25f), rotación, 3);
        Ladrillo(malla, pie + Vector3.up * (altura + 1.07f), new Vector3(.83f, .2f, .86f), rotación, 4);
    }

    private static void Helecho(BrickMeshBuilder malla, Vector3 pie, float tamaño, float giro)
    {
        for (int rama = 0; rama < 6; rama++)
        {
            Quaternion eje = Quaternion.Euler(0, giro + rama * 60f, 0);
            for (int i = 0; i < 3; i++)
            {
                Vector3 punto = pie + (eje * Vector3.forward * (.2f + i * .23f) + Vector3.up * (.13f + .16f * i)) * tamaño;
                Ladrillo(malla, punto, new Vector3(.38f - i * .079f, .085f, .32f) * tamaño,
                    eje * Quaternion.Euler(-31f + i * 16f, 0f, 0f), rama % 2 == 0 ? 3 : 4);
            }
        }
    }

    private static void Flores(BrickMeshBuilder malla, Vector3 pie, float giro, int color)
    {
        for (int flor = 0; flor < 3; flor++)
        {
            Quaternion eje = Quaternion.Euler(0f, giro + flor * 120f, 0f);
            Vector3 tallo = pie + eje * Vector3.forward * .29f;
            float altura = .23f + flor * .085f;
            Ladrillo(malla, tallo + Vector3.up * altura / 2, new Vector3(.08f, altura, .08f), eje, 3);
            Vector3 corona = tallo + Vector3.up * altura;
            for (int pétalo = 0; pétalo < 4; pétalo++)
            {
                Quaternion orientación = Quaternion.Euler(0, giro + pétalo * 90f, 0);
                Ladrillo(malla, corona + orientación * Vector3.forward * .092f,
                    new Vector3(.12f, .077f, .15f), orientación, color);
            }
            malla.AddStud(Matrix4x4.TRS(corona + Vector3.up * .039f, eje, Vector3.one), .064f, .038f, .006f, 8, 10);
        }
    }

    private static void Roca(BrickMeshBuilder malla, Vector3 pie, float giro)
    {
        var eje = Quaternion.Euler(0, giro, 0);
        Ladrillo(malla, pie + Vector3.up * .24f, new Vector3(1.4f, .53f, .87f), eje, 5);
        Ladrillo(malla, pie + Vector3.up * .54f, new Vector3(.87f, .22f, .7f), eje, 2);
    }

    private static void Farol(BrickMeshBuilder malla, Vector3 pie)
    {
        Ladrillo(malla, pie + Vector3.up * .14f, new Vector3(.98f, .33f, .98f), Quaternion.identity, 5);
        Ladrillo(malla, pie + Vector3.up * .64f, new Vector3(.36f, .77f, .36f), Quaternion.identity, 1);
        Ladrillo(malla, pie + Vector3.up * 1.08f, new Vector3(.54f, .32f, .54f), Quaternion.identity, 10);
        Ladrillo(malla, pie + Vector3.up * 1.27f, new Vector3(.7f, .17f, .7f), Quaternion.identity, 2);
    }

    private static void Ladrillo(BrickMeshBuilder malla, Vector3 punto, Vector3 tamaño, Quaternion giro, int material)
    {
        if (Mathf.Min(tamaño.x, tamaño.y, tamaño.z) >= .2f)
        {
            malla.AddBox(Matrix4x4.TRS(punto, giro, Vector3.one), tamaño, .028f, material);
            return;
        }

        // Las hojas finas y las flores conservan su silueta con seis caras planas.
        Vector3 mitad = tamaño * .5f;
        for (int eje = 0; eje < 3; eje++)
            for (int lado = -1; lado <= 1; lado += 2)
            {
                int u = (eje + 1) % 3, v = (eje + 2) % 3;
                Vector3 normal = Vector3.zero;
                normal[eje] = lado;
                Vector3 centro = Vector3.Scale(normal, mitad);
                Vector3 ancho = Vector3.zero, alto = Vector3.zero;
                ancho[u] = mitad[u];
                alto[v] = mitad[v];
                Vector3 A(Vector3 esquina) => punto + giro * (centro + esquina);
                malla.AddQuadRaw(A(-ancho - alto), A(ancho - alto), A(ancho + alto), A(-ancho + alto), giro * normal, material);
            }
    }

    private static float Variar(System.Random azar, float mínimo, float máximo)
        => Mathf.Lerp(mínimo, máximo, (float)azar.NextDouble());

    private void GuardarMalla(string nombre, BrickMeshBuilder constructor)
    {
        Mesh malla = constructor.ToMesh(nombre, out var claves);
        if (!malla) return;
        if (materiales == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader ondas = Resources.Load<Shader>("OndasBosque");
            materiales = new Material[Paleta.Length];
            for (int i = 0; i < Paleta.Length; i++)
            {
                bool agua = i >= 11;
                var material = new Material(agua && ondas ? ondas : shader) { color = Paleta[i] };
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", agua ? .79f : .16f);
                if (material.HasProperty("_Ondas")) material.SetFloat("_Ondas", i == 13 ? .06f : .21f);
                materiales[i] = material;
            }
        }
        var objeto = new GameObject(nombre, typeof(MeshFilter), typeof(MeshRenderer));
        objeto.transform.SetParent(transform, false);
        objeto.GetComponent<MeshFilter>().sharedMesh = malla;
        objeto.GetComponent<MeshRenderer>().sharedMaterials = claves.ConvertAll(clave => materiales[clave]).ToArray();
        mallas.Add(malla);
    }

    private void OnDestroy()
    {
        foreach (Mesh malla in mallas) Destroy(malla);
        if (materiales == null) return;
        foreach (Material material in materiales) Destroy(material);
    }
}
