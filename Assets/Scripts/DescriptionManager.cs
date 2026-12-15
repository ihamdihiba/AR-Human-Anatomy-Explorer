using UnityEngine;
using UnityEngine.UI;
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

    public OllamaManager ollamaManager;
    public Button explainAIButton;

    private string currentPart;
    private int requestVersion;

    private Dictionary<string, string> descriptions =
        new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
private void OnEnable()
{
    OrganPartSelector.PartSelected += ShowDescription;
    OrganPartSelector.SelectionCleared += HideDescription;
    OrganSpawnManager.OrganCleared += HideDescription;
}

private void OnDisable()
{
    OrganPartSelector.PartSelected -= ShowDescription;
    OrganPartSelector.SelectionCleared -= HideDescription;
    OrganSpawnManager.OrganCleared -= HideDescription;
}
    void Awake()
    {
        HideDescription();

        if (explainAIButton != null)
        {
            explainAIButton.onClick.AddListener(ExplainWithAI);
        }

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
        requestVersion++;
        currentPart = CleanName(partName);

        titleText.text = currentPart.Replace(
            "Hemispheret", "Hemisphere");

        if (descriptions.TryGetValue(
            currentPart, out string result))
        {
            descriptionText.text = result;
        }
        else
        {
            descriptionText.text =
                "Description not available.";
        }

        descriptionPanel.SetActive(true);

        if (explainAIButton != null)
            explainAIButton.interactable = true;
    }

    public void ExplainWithAI()
    {
        if (ollamaManager == null ||
            string.IsNullOrEmpty(currentPart))
            return;

        int version = ++requestVersion;
        string previousText = descriptionText.text;

        descriptionText.text = "AI is generating...";

        explainAIButton.interactable = false;

        StartCoroutine(
            ollamaManager.GenerateDescription(
                currentPart,
                result =>
                {
                    if (version != requestVersion)
                        return;

                    if (string.IsNullOrWhiteSpace(result))
                    {
                        descriptionText.text = previousText;
                        Debug.LogWarning("AI unavailable.");
                    }
                    else
                    {
                        descriptionText.text =
                            "AI-generated:\n" + result;
                    }

                    explainAIButton.interactable = true;
                }
            )
        );
    }

    public void HideDescription()
    {
        requestVersion++;

        if (descriptionPanel != null)
            descriptionPanel.SetActive(false);
    }

    [ContextMenu("Test Brainstem")]
    public void TestBrainstem()
    {
        if (Application.isPlaying)
            ShowDescription("Brainstem");
    }
}