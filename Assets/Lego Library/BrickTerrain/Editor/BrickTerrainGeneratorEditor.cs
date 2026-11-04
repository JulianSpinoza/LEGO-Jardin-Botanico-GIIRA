using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BrickTerrain.EditorTools
{
    [CustomEditor(typeof(BrickTerrainGenerator))]
    public class BrickTerrainGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var gen = (BrickTerrainGenerator)target;

            EditorGUILayout.Space(10);
            if (GUILayout.Button("Generar terreno", GUILayout.Height(32)))
                Run(gen);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Nueva semilla"))
            {
                Undo.RecordObject(gen, "Nueva semilla");
                gen.seed = Random.Range(0, 1000000);
                Run(gen);
            }
            if (GUILayout.Button("Limpiar"))
            {
                gen.Clear();
                MarkDirty(gen);
            }
            EditorGUILayout.EndHorizontal();
        }

        static void Run(BrickTerrainGenerator gen)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            gen.Generate();
            Debug.Log($"BrickTerrain generado en {sw.ElapsedMilliseconds} ms");
            MarkDirty(gen);
        }

        static void MarkDirty(BrickTerrainGenerator gen)
        {
            EditorUtility.SetDirty(gen);
            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(gen.gameObject.scene);
        }
    }
}
