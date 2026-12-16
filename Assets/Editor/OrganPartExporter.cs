
using UnityEngine;
using UnityEditor;
using System.IO;
using System.Text;

public class OrganPartExporter
{
    [MenuItem("Tools/Export Organ Parts")]
    public static void ExportParts()
    {
        StringBuilder result = new StringBuilder();

        string[] organs =
        {
            "brain", "heart", "intestines",
            "liver", "lungs", "spleen", "stomach"
        };

        foreach (string organ in organs)
        {
            string path =
                "Assets/Prefabs/Organs/" + organ + ".prefab";

            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab == null)
            {
                Debug.LogWarning("Missing prefab: " + organ);
                continue;
            }

            result.AppendLine("\nORGAN: " + organ);

            foreach (MeshRenderer mesh in
                prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                result.AppendLine(mesh.gameObject.name);
            }
        }

        File.WriteAllText("Assets/OrganParts.txt", result.ToString());

        AssetDatabase.Refresh();
        Debug.Log("Organ parts exported successfully!");
    }
}
