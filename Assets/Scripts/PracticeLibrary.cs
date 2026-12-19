
using System.Collections.Generic;
using UnityEngine;

// All practice passages are written for this game, not taken from existing works.
internal static class PracticeLibrary
{
    private static readonly string[] EnglishWords =
    {
        "apple", "arrow", "autumn", "book", "bridge", "button", "camera", "cloud",
        "coffee", "computer", "flower", "forest", "garden", "guitar", "island",
        "keyboard", "library", "light", "morning", "mountain", "music", "night",
        "ocean", "paper", "pencil", "rainbow", "river", "school", "screen",
        "station", "summer", "window", "winter", "yellow",
    };

    private static readonly string[][] Passages =
    {
        new[]
        {
            "朝の駅に着くと、まだホームに人はほとんどいませんでした。｜あさのえきにつくと、まだほーむにひとはほとんどいませんでした。",
            "ベンチに座り、かばんから読みかけの本を取り出します。｜べんちにすわり、かばんからよみかけのほんをとりだします。",
            "風がページをめくるので、窓のある待合室へ移りました。｜かぜがぺーじをめくるので、まどのあるまちあいしつへうつりました。",
            "電車が来るまでに、ちょうど一章を読み終えました。｜でんしゃがくるまでに、ちょうどいっしょうをよみおえました。",
        },
        new[]
        {
            "雨が上がり、通りに面した小さな花屋が店を開けました。｜あめがあがり、とおりにめんしたちいさなはなやがみせをあけました。",
            "店先の鉢には、黄色い花が何本も並んでいます。｜みせさきのはちには、きいろいはながなんぼんもならんでいます。",
            "一鉢を選ぶと、店の人は育て方を紙に書いてくれました。｜ひとはちをえらぶと、みせのひとはそだてかたをかみにかいてくれました。",
            "家に帰り、いちばん日が当たる窓辺に置きました。｜いえにかえり、いちばんひがあたるまどべにおきました。",
        },
        new[]
        {
            "夕方の図書室では、時計の音だけが聞こえていました。｜ゆうがたのとしょしつでは、とけいのおとだけがきこえていました。",
            "棚をゆっくり歩いていると、海の写真が載った本を見つけました。｜たなをゆっくりあるいていると、うみのしゃしんがのったほんをみつけました。",
            "窓際の席でページを開くと、港の地図が出てきました。｜まどぎわのせきでぺーじをひらくと、みなとのちずがでてきました。",
            "行ってみたい場所の名前を、帰る前に手帳へ書き留めました。｜いってみたいばしょのなまえを、かえるまえにてちょうへかきとめました。",
        },
    };

    public static CreatorProject Build(CreatorMode mode)
    {
        if (mode == CreatorMode.Japanese) return null;

        var practice = new CreatorProject
        {
            title = mode == CreatorMode.EnglishWords ? "英単語の練習" : "長文の練習",
            mode = mode,
            timeSeconds = mode == CreatorMode.EnglishWords ? 90 : 180,
            muteMissSound = true,
        };

        if (mode == CreatorMode.EnglishWords)
        {
            var words = new List<string>(EnglishWords);
            for (int i = 0; i < 12; i++)
            {
                int selected = Random.Range(i, words.Count);
                (words[i], words[selected]) = (words[selected], words[i]);
                practice.questions.Add(new Question { question = words[i], furigana = words[i] });
            }
        }
        else
        {
            foreach (string line in Passages[Random.Range(0, Passages.Length)])
            {
                int split = line.IndexOf('｜');
                practice.questions.Add(new Question
                {
                    question = line.Substring(0, split),
                    furigana = line.Substring(split + 1),
                });
            }
        }
        return practice;
    }
}
