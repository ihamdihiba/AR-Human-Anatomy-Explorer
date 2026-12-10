using UnityEngine;
using TMPro;
using System;
using System.Collections.Generic;

public class DescriptionManager : MonoBehaviour
{
    [Serializable]
    public class PartDescription
    {
        public string organ;
        public string name;
        public string description;
    }

    [Serializable]
    public class DescriptionDatabase
    {
        public PartDescription[] parts;
    }

    public GameObject descriptionPanel;
    public TMP_Text titleText;
    public TMP_Text descriptionText;

    private Dictionary<string, string> descriptions =
        new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);

    void Awake()
    {
        HideDescription();

        TextAsset jsonFile =
            Resources.Load<TextAsset>("descriptions");

        if (jsonFile == null)
        {
            Debug.LogError("descriptions.json not found!");
            return;
        }

        DescriptionDatabase database =
            JsonUtility.FromJson<DescriptionDatabase>(
                jsonFile.text);

        if (database == null || database.parts == null)
        {
            Debug.LogError("Invalid descriptions.json!");
            return;
        }

        foreach (PartDescription part in database.parts)
        {
            descriptions[CleanName(part.name)] =
                part.description;
        }

        Debug.Log(descriptions.Count +
            " anatomical descriptions loaded.");
    }

    private string CleanName(string partName)
    {
        return partName.Replace("_", " ").Trim();
    }

    public void ShowDescription(string partName)
    {
        if (descriptionPanel == null ||
            titleText == null ||
            descriptionText == null)
            return;

        string cleanName = CleanName(partName);

        titleText.text = cleanName.Replace(
            "Hemispheret", "Hemisphere");

        if (descriptions.TryGetValue(
            cleanName, out string result))
        {
            descriptionText.text = result;
        }
        else
        {
            descriptionText.text =
                "Description not available.";
        }

        descriptionPanel.SetActive(true);
    }

    public void HideDescription()
    {
        if (descriptionPanel != null)
        {
            descriptionPanel.SetActive(false);
        }
    }
}