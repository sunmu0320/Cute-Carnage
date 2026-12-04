using System;

[Serializable]
public struct InteractablePromptData
{
    public string actionText;
    public int woodCost;
    public int scrapCost;
    public bool canAfford;
    public bool isRepair; // night repair: the prompt shows the repair icon + cost instead of text

    public static InteractablePromptData CreateSimple(string actionText)
    {
        return new InteractablePromptData
        {
            actionText = actionText,
            woodCost = 0,
            scrapCost = 0,
            canAfford = true
        };
    }
}
