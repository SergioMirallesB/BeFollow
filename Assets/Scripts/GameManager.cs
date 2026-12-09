
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [Header("Game Settings")]
    [SerializeField] private int requiredSheep = 5;

    private int rescuedSheep = 0;
    private bool gameWon = false;

    public void RegisterSheepRescued()
    {
        if (gameWon)
            return;

        rescuedSheep++;

        Debug.Log(
            "Ovejas rescatadas: " +
            rescuedSheep + "/" + requiredSheep
        );

        if (rescuedSheep >= requiredSheep)
        {
            WinGame();
        }
    }

    private void WinGame()
    {
        gameWon = true;

        Debug.Log(
            "¡ENHORABUENA! ¡HAS RESCATADO A TODO EL REBAÑO!"
        );
    }

    private void OnGUI()
    {
        GUI.skin.label.fontSize = 24;

        GUI.Label(
            new Rect(20, 20, 350, 40),
            "Ovejas: " + rescuedSheep + "/" + requiredSheep
        );

        if (gameWon)
        {
            GUI.skin.label.fontSize = 36;

            GUI.Label(
                new Rect(20, 80, 600, 60),
                "¡HAS RESCATADO A TODO EL REBAÑO!"
            );
        }
    }
}
