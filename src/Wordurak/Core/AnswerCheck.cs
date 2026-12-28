namespace Wordurak.Core;

public enum Verdict
{
    Right,
    Blank,

    /// <summary>Anlamca doğru ama aranan kelime değil.</summary>
    Also,
    Wrong,
}

public enum MarkKind
{
    Right,
    Wrong,

    /// <summary>Burada yazılmamış bir harf var; hangi harf olduğu söylenmez.</summary>
    Missing,
}

public readonly record struct LetterMark(char Letter, MarkKind Kind);

/// <summary>Yazılan yanıtın denetimi: doğru mu, değilse nesi yanlış.</summary>
/// <param name="Pattern">Aranan kelimenin ilk harfi ve harf sayısı; harfleri göstermenin işe yaramadığı yanıtlarda.</param>
/// <param name="Reason">Kelime doğru, biçimi yanlışsa nedeni; doğrusu gösterilirken de söylenir.</param>
public sealed record AnswerCheck(
    Verdict Verdict, string Message, IReadOnlyList<LetterMark> Marks, string Pattern = "", string Reason = "")
{
    public static AnswerCheck Run(WordBook book, Exercise exercise, string typed)
    {
        typed = Normalize(typed);
        if (typed.Length == 0)
            return new(Verdict.Blank, "", []);

        if (!exercise.AsksPair)
            return CheckWord(book, exercise, exercise.Answer, typed);

        var parts = typed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var cut = exercise.Answer.IndexOf(' ');
        var (word, partner) = (exercise.Answer[..cut], exercise.Answer[(cut + 1)..]);
        var check = CheckWord(book, exercise, word, parts[0]);
        if (check.Verdict != Verdict.Right)
            return check.Pattern == "" ? check : check with { Pattern = check.Pattern + " + …" };
        if (parts.Length == 1)
            return new(Verdict.Also, $"“{parts[0]}” doğru. Yanına bir kelime daha gerekiyor.", []);
        if (parts[1] == Normalize(partner))
            return check;
        return exercise.Gap!.Accept?.Select(Normalize).Contains($"{Normalize(word)} {parts[1]}") == true
            ? new(Verdict.Right, $"“{typed}” da olur, yaygını “{exercise.Answer}”.", [])
            : new(Verdict.Wrong, $"“{parts[0]}” doğru, yanındaki değil.", []);
    }

    private static AnswerCheck CheckWord(WordBook book, Exercise exercise, string answer, string typed)
    {
        var accepted = WithVariants(book, answer).ToList();
        if (accepted.Contains(typed))
            return new(Verdict.Right, "", []);

        var pattern = string.Join(' ', accepted[0].Select((letter, i) => i == 0 ? letter : '_'));
        if (exercise.Also.Select(Normalize).Contains(typed))
            return new(Verdict.Also, "Bu da olur, ama aradığım başka bir kelime.", [], pattern);

        if (exercise.Kind == ExerciseKind.Build)
        {
            return new(Verdict.Wrong, "Sırası karışmış.",
                [.. typed.Zip(accepted[0], (t, a) => new LetterMark(t, t == a ? MarkKind.Right : MarkKind.Wrong))]);
        }

        if (exercise.Word.Forms.SelectMany(f => WithVariants(book, f))
            .Concat(WithVariants(book, exercise.Word.Text).SelectMany(Word.Derived)).Contains(typed))
        {
            var reason = FormReason(exercise.Word, accepted[0]);
            return new(Verdict.Wrong, "Kelime doğru. " + reason, [], Reason: reason);
        }

        var check = Compare(typed, accepted.MinBy(a => Distances(typed, a)[typed.Length, a.Length])!);
        // Harfleri göstermeye değmeyecek kadar uzak yanıt.
        if (check.Marks.Count > 0)
            return check;
        // Karşılık listesi eksik olabilir: ipucundaki harfle başlamayan yanıt, başka bir doğru kelime sayılır.
        return typed[0] != accepted[0][0]
            ? new(Verdict.Also, $"Aradığım kelime “{accepted[0][0]}” ile başlıyor.", [], pattern)
            : check with { Pattern = pattern };
    }

    /// <summary>Cümle neden bu biçimi istiyor. "Geçmiş" denmez: aynı biçim edilgen cümlede de geçer.</summary>
    private static string FormReason(Word word, string answer) =>
        answer == Normalize(word.Text) ? "Burada yalın hâli gerekiyor."
        : answer.EndsWith("ing") ? "Burada -ing'li biçimi gerekiyor."
        : answer.EndsWith("ed") ? "Burada -ed'li biçimi gerekiyor."
        : !answer.EndsWith('s') ? "Buradaki biçimi düzensizdir, -ed almaz."
        : word.Pos == "n" ? "Burada çoğulu gerekiyor."
        : "Özne he, she ya da it; sonuna -s gelir.";

    /// <summary>Büyük-küçük harf, çevredeki boşluk ve sondaki noktalama önemsizdir; Türkçe klavyenin ı ve İ'si i sayılır.</summary>
    public static string Normalize(string text) => text
        .Replace('I', 'i').Replace('İ', 'i').Replace('ı', 'i')
        .ToLowerInvariant()
        .TrimEnd(' ', '.', ',', ';', ':', '!', '?', '…')
        .Trim();

    private static IEnumerable<string> WithVariants(WordBook book, string text)
    {
        text = Normalize(text);
        return book.Variants.GetValueOrDefault(text, []).Prepend(text);
    }

    private static AnswerCheck Compare(string typed, string answer)
    {
        var distances = Distances(typed, answer);
        var distance = distances[typed.Length, answer.Length];
        var sameLetters = typed.Order().SequenceEqual(answer.Order());

        // Yarısı tutmuyorsa harf harf göstermek yol göstermez.
        if (!sameLetters && distance * 2 >= answer.Length)
            return new(Verdict.Wrong, "Bu değil.", []);

        var marks = Align(typed, answer, distances);
        var message = sameLetters ? "Sırası karışmış."
            : distance == 1 && typed.Length < answer.Length ? "Bir harf eksik."
            : distance == 1 && typed.Length > answer.Length ? "Bir harf fazla."
            : distance == 1 ? "Bir harf yanlış."
            : marks.All(m => m.Kind != MarkKind.Wrong) ? "Birkaç harf eksik."
            : "Birkaç harf farklı.";
        return new(Verdict.Wrong, message, marks);
    }

    /// <summary>Düzenleme uzaklığı tablosu; yan yana iki harfin yer değiştirmesi tek hata sayılır.</summary>
    private static int[,] Distances(string typed, string answer)
    {
        var d = new int[typed.Length + 1, answer.Length + 1];
        for (var i = 0; i <= typed.Length; i++)
        {
            for (var j = 0; j <= answer.Length; j++)
            {
                if (i == 0 || j == 0)
                {
                    d[i, j] = i + j;
                    continue;
                }
                var change = typed[i - 1] == answer[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(d[i - 1, j - 1] + change, Math.Min(d[i - 1, j], d[i, j - 1]) + 1);
                if (IsSwap(typed, answer, i, j))
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        }
        return d;
    }

    /// <summary>Tabloyu sondan başa izleyip her harfin doğru, yanlış ya da eksik olduğunu çıkarır.</summary>
    private static List<LetterMark> Align(string typed, string answer, int[,] d)
    {
        var marks = new List<LetterMark>();
        var (i, j) = (typed.Length, answer.Length);
        while (i > 0 || j > 0)
        {
            if (i > 0 && j > 0 && typed[i - 1] == answer[j - 1] && d[i, j] == d[i - 1, j - 1])
            {
                marks.Add(new(typed[--i], MarkKind.Right));
                j--;
            }
            else if (IsSwap(typed, answer, i, j) && d[i, j] == d[i - 2, j - 2] + 1)
            {
                marks.Add(new(typed[--i], MarkKind.Wrong));
                marks.Add(new(typed[--i], MarkKind.Wrong));
                j -= 2;
            }
            else if (i > 0 && j > 0 && d[i, j] == d[i - 1, j - 1] + 1)
            {
                marks.Add(new(typed[--i], MarkKind.Wrong));
                j--;
            }
            else if (i > 0 && d[i, j] == d[i - 1, j] + 1)
            {
                marks.Add(new(typed[--i], MarkKind.Wrong));
            }
            else
            {
                marks.Add(new('_', MarkKind.Missing));
                j--;
            }
        }
        marks.Reverse();
        return marks;
    }

    private static bool IsSwap(string typed, string answer, int i, int j) =>
        i > 1 && j > 1 && typed[i - 1] == answer[j - 2] && typed[i - 2] == answer[j - 1] && typed[i - 1] != typed[i - 2];
}
