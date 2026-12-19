using UnityEngine;
using UnityEngine.UI;

public class HandImage : MonoBehaviour
{
    [SerializeField] private TypingManager TM;
    public Image Hand;
    public Sprite[] sprites;

    private void OnEnable()
    {
        if (TM != null)
        {
            TM.OnNextCharacter += UpdateHandImage;
        }
        UpdateHandImage(TM != null ? TM.Tm() : string.Empty);
    }

    private void OnDisable()
    {
        if (TM != null)
        {
            TM.OnNextCharacter -= UpdateHandImage;
        }
    }

    private void UpdateHandImage(string nextCharacter)
    {
        int finger = nextCharacter switch
        {
            "a" or "q" or "z" or "1" or "!" => 0,
            "s" or "w" or "x" or "2" => 1,
            "d" or "e" or "c" or "3" => 2,
            "f" or "r" or "v" or "t" or "g" or "b" or "4" or "5" => 3,
            "j" or "u" or "m" or "y" or "h" or "n" or "6" or "7" => 4,
            "k" or "i" or "," or "8" => 5,
            "l" or "o" or "." or "9" => 6,
            ";" or "p" or "/" or "-" or "[" or "]" or "?" or "0" => 7,
            _ => -1
        };

        Hand.enabled = finger >= 0 && sprites != null && finger < sprites.Length && sprites[finger] != null;
        if (Hand.enabled)
        {
            Hand.sprite = sprites[finger];
        }
    }
}
