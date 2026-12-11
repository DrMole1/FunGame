using System.Text;

// V0.8.6 (17.4, S7) : texte de la Lettre LIV (Bureau SYM), traduit dans la langue du joueur et coupé en lignes courtes pour tenir sur
// la feuille noircie de la planche du Protocole (encre blanche ; ProtocolText le réduit ensuite pour qu'il tienne dans la page).
public static class LivLetter
{
    static readonly string[] Paragraphs =
    {
        "Bonjour Sergei,",
        "Je sais que tu préfères rester seul, ainsi je t'écris cette lettre.",
        "La Direction aimerait savoir pourquoi le budget annuel alloué à ton pôle est quatre fois plus élevé que l'an dernier. Il se raconte que personne n'a donné son accord, mais tu as quand même reçu l'argent.",
        "Je ne te reproche pas d'avoir besoin de moyens, je sais que le coût des automates reste élevé.",
        "Mais la Direction souhaite que tu lui rendes des comptes.",
        "On pourra en parler quand tu auras le temps.",
    };
    const string Signature = "Dr. Vosiliev";
    const int LineChars = 40;

    public static string Text()
    {
        var sb = new StringBuilder();
        foreach (string p in Paragraphs) sb.Append(Wrap(Loc.T(p))).Append('\n');
        sb.Append('\n').Append(Loc.T(Signature));
        return sb.ToString();
    }

    // Coupe un paragraphe en lignes d'au plus LineChars caractères, entre les mots.
    static string Wrap(string text)
    {
        var sb = new StringBuilder();
        int line = 0;
        foreach (string word in text.Split(' '))
        {
            if (word.Length == 0) continue;
            if (line > 0 && line + 1 + word.Length > LineChars) { sb.Append('\n'); line = 0; }
            else if (line > 0) { sb.Append(' '); line++; }
            sb.Append(word);
            line += word.Length;
        }
        return sb.ToString();
    }
}
