using UnityEngine;

/// <summary>
/// TEMPORARY on-screen text for testing (stage 3). The real HUD comes in stage 4.
/// Shows bananas, keys, score, health and lives, plus door hints.
/// </summary>
public class DebugHUD : MonoBehaviour
{
    private HealthSystem health;
    private string doorMessage = "";
    private float messageUntil;

    private void OnEnable() { DoorUnlock.OnDoorMessage += HandleDoorMessage; PuzzleHub.OnMessage += HandleDoorMessage; }
    private void OnDisable() { DoorUnlock.OnDoorMessage -= HandleDoorMessage; PuzzleHub.OnMessage -= HandleDoorMessage; }

    private void HandleDoorMessage(string msg)
    {
        doorMessage = msg;
        messageUntil = Time.time + 2.5f;
    }

    private void OnGUI()
    {
        if (health == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) health = p.GetComponent<HealthSystem>();
        }
        CollectibleManager c = CollectibleManager.Instance;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 22;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = Color.white;

        string text = "Bananas: " + c.Bananas + " / " + c.TotalBananas +
                      "   Golden: " + c.GoldenBananas + " / " + c.TotalGoldenBananas +
                      "   Treasure: " + c.Treasures + " / " + c.TotalTreasures +
                      "   Keys: " + c.KeyCount +
                      "   Score: " + GameManager.Instance.TotalScore;
        if (health != null) text += "\nHealth: " + health.CurrentHealth + " / " + health.maxHealth + "   Lives: " + health.CurrentLives;
        GUI.Label(new Rect(14, 10, Screen.width - 20, 80), text, style);

        if (Time.time < messageUntil)
        {
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 30;
            style.normal.textColor = new Color(1f, 0.9f, 0.3f);
            GUI.Label(new Rect(0, Screen.height * 0.25f, Screen.width, 60), doorMessage, style);
        }
    }
}
