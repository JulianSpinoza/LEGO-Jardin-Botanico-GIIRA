using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BrickTerrain.EditorTools
{
    [CustomEditor(typeof(BrickFlowerGarden))]
    public class BrickFlowerGardenEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var g = (BrickFlowerGarden)target;
            var s = g.Surface;

            if (s == null)
            {
                EditorGUILayout.HelpBox(
                    "No hay terreno. Añade este componente al mismo GameObject que BrickTerrainGenerator " +
                    "o BrickShapeTerrain, o arrastra el terreno al campo Terrain.",
                    MessageType.Error);
            }
            else if (!s.HasSurfaceData)
            {
                EditorGUILayout.HelpBox(
                    "El terreno no tiene datos en memoria (Unity los borra al recompilar o reabrir la escena). " +
                    "Usa \"Regenerar terreno y flores\" (misma semilla = mismo terreno).",
                    MessageType.Warning);
            }

            bool anyFlower = false;
            if (g.flowers != null)
                foreach (var f in g.flowers)
                    if (f != null && f.IsValid) { anyFlower = true; break; }
            if (!anyFlower)
                EditorGUILayout.HelpBox("Asigna al menos un Prefab de flor en Flowers.", MessageType.Warning);

            bool anyMat = false;
            if (g.flowerMaterials != null)
                foreach (var m in g.flowerMaterials)
                    if (m != null) { anyMat = true; break; }
            if (!anyMat)
                EditorGUILayout.HelpBox("Flower Materials está vacío: las flores conservan sus materiales originales.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            bool changed = EditorGUI.EndChangeCheck();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField($"Flores en escena: {g.FlowerCount}", EditorStyles.miniBoldLabel);

            using (new EditorGUI.DisabledScope(s == null))
            {
                if (GUILayout.Button("Generar flores", GUILayout.Height(30))) Run(g);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Nueva semilla"))
                {
                    Undo.RecordObject(g, "Nueva semilla de flores");
                    g.seed = Random.Range(0, 1000000);
                    Run(g);
                }
                if (GUILayout.Button("Limpiar flores"))
                {
                    g.Clear();
                    MarkDirty(g);
                }
                EditorGUILayout.EndHorizontal();

                if (GUILayout.Button("Regenerar terreno y flores"))
                {
                    s.Generate();
                    if (!g.autoRegenerate) g.Generate();
                    if (s is Object so) EditorUtility.SetDirty(so);
                    MarkDirty(g);
                }
            }

            // Si cambias algo con flores ya puestas, se rehacen al momento
            if (changed && g.autoRegenerate && g.FlowerCount > 0 && s != null && s.HasSurfaceData)
                Run(g);
        }

        static void Run(BrickFlowerGarden g)
        {
            int n = g.Generate();
            Debug.Log($"BrickFlowerGarden: {n} flores plantadas.", g);
            MarkDirty(g);
        }

        static void MarkDirty(BrickFlowerGarden g)
        {
            EditorUtility.SetDirty(g);
            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(g.gameObject.scene);
        }
    }
}
