using UnityEngine;

internal sealed class MatrixSettings
{
    // Keep the 0.1.0 PlayerPrefs indices stable.
    internal static readonly string[] Labels = {
        "Яркость мира", "Яркость кода", "Оттенок", "Интенсивность", "Толщина контура",
        "Чувствительность", "Размер знаков", "Плотность", "Скорость", "Длина следа",
        "Свечение", "Дальность", "Помехи Glitch", "Качество", "Глубина MR", "Громкость", "Частота"
    };
    internal static readonly string[] Profiles = { "Кино", "Мягкий свет", "Ливень" };
    private static readonly float[][] Looks = {
        new[] { .32f, .86f, 0f, .94f, .25f, .56f, .54f, .87f, .44f, .67f, .54f, .72f, .24f },
        new[] { .72f, .56f, .12f, .58f, .19f, .43f, .63f, .62f, .24f, .51f, .28f, .63f, .12f },
        new[] { .17f, .97f, .03f, 1f, .34f, .67f, .39f, 1f, .77f, .91f, .78f, .95f, .47f }
    };
    private static readonly float[] SystemDefaults = { 1f, 1f, .22f, 0f };
    private readonly float[] values = new float[Labels.Length];
    internal float this[int i] => values[i];
    internal Color Tint => Color.HSVToRGB(Mathf.Lerp(.342f, .56f, values[2]), .99f, 1f);
    internal int Profile
    {
        get
        {
            for (var p = 0; p < Looks.Length; p++)
            {
                var match = true;
                for (var i = 0; i < Looks[p].Length; i++)
                    if (Mathf.Abs(values[i] - Looks[p][i]) > .001f) { match = false; break; }
                if (match) return p;
            }
            return -1;
        }
    }

    internal void Load()
    {
        for (var i = 0; i < values.Length; i++)
        {
            var fallback = i < Looks[0].Length ? Looks[0][i] : SystemDefaults[i - Looks[0].Length];
            values[i] = Mathf.Clamp01(PlayerPrefs.GetFloat("MatrixMR." + i, fallback));
        }
    }

    private void Store(int index, float value)
    {
        if (values[index] == value) return;
        values[index] = value;
        PlayerPrefs.SetFloat("MatrixMR." + index, value);
    }

    internal void ApplyProfile(int profile)
    {
        var look = Looks[profile];
        for (var i = 0; i < look.Length; i++) Store(i, look[i]);
    }

    internal void Adjust(int index, float delta)
    {
        Store(index, index == 14 || index == 16 ? (delta > 0 ? 1f : 0f) : Mathf.Clamp01(values[index] + delta));
    }

    internal string ValueText(int index)
    {
        return index switch
        {
            2 => Mathf.RoundToInt(Mathf.Lerp(.342f, .56f, values[2]) * 360) + "°",
            8 when values[8] == 0 => "Стоп",
            11 => Mathf.Lerp(2, 14, values[11]).ToString("F1") + " м",
            14 => values[14] > .5f ? "Вкл" : "Выкл",
            16 => values[16] > .5f ? "90 Гц" : "72 Гц",
            _ => Mathf.RoundToInt(values[index] * 100) + "%"
        };
    }

    internal void Reset()
    {
        for (var i = 0; i < values.Length; i++) PlayerPrefs.DeleteKey("MatrixMR." + i);
        Load();
        PlayerPrefs.Save();
    }
}
