using UnityEngine;

internal sealed class MatrixSettings
{
    internal static readonly string[] Labels = {
        "Яркость мира", "Яркость кода", "Цвет кода", "Прозрачность", "Толщина контура",
        "Чувствительность", "Размер символов", "Плотность", "Скорость", "Длина следа",
        "Свечение", "Дальность", "Помехи", "Качество", "Глубина", "Громкость", "90 Гц"
    };
    private static readonly float[] Defaults = {
        .42f, .8f, 0f, .65f, .4f, .57f, .38f, .72f, .45f, .6f, .42f, .65f, .26f, 1f, 1f, .22f, 0f
    };
    private readonly float[] values = (float[])Defaults.Clone();
    internal float this[int i] => values[i];

    internal void Load()
    {
        for (var i = 0; i < values.Length; i++)
            values[i] = Mathf.Clamp01(PlayerPrefs.GetFloat("MatrixMR." + i, Defaults[i]));
    }

    internal void Adjust(int index, float delta)
    {
        values[index] = (index == 14 || index == 16) ? (delta > 0 ? 1f : 0f) : Mathf.Clamp01(values[index] + delta);
        PlayerPrefs.SetFloat("MatrixMR." + index, values[index]);
    }

    internal void Reset()
    {
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = Defaults[i];
            PlayerPrefs.DeleteKey("MatrixMR." + i);
        }
        PlayerPrefs.Save();
    }
}

