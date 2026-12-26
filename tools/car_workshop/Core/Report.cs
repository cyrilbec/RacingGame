using System.Globalization;
using System.Text;

namespace CarWorkshop;

/// <summary>Mesures en texte, une colonne par essai.</summary>
public static class Report
{
    public static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static string Show(double value, int decimals) => double.IsNaN(value) ? "-" : value.ToString("F" + decimals, French);

    /// <summary>Écart signé ; vide quand il ne se voit pas à la précision affichée.</summary>
    public static string Gap(double a, double b, int decimals)
    {
        if (double.IsNaN(a) && double.IsNaN(b) || Show(a, decimals) == Show(b, decimals)) return "";
        if (double.IsNaN(a) || double.IsNaN(b)) return "change";
        string sign = b > a ? "+" : "";
        (a, b) = (Math.Round(a, decimals), Math.Round(b, decimals));
        return sign + Show(b - a, decimals) + (Math.Abs(a) > 1e-6 ? $" ({sign}{100 * (b - a) / Math.Abs(a):0} %)" : "");
    }

    public static string Table(Result[] a, Result[]? b, string nameA, string nameB)
    {
        StringBuilder text = new();
        for (int i = 0; i < a.Length; i++)
        {
            text.AppendLine($"{a[i].Name,-34} {nameA,10}{(b is null ? "" : $" {nameB,10}   écart")}");
            for (int m = 0; m < a[i].Metrics.Length; m++)
            {
                Metric x = a[i].Metrics[m];
                string row = $"  {x.Name,-32} {Show(x.Value, x.Decimals),10}";
                if (b is not null) row += $" {Show(b[i].Metrics[m].Value, x.Decimals),10}   {Gap(x.Value, b[i].Metrics[m].Value, x.Decimals),-18}";
                text.AppendLine($"{row} {x.Unit}  [{x.Key}]");
            }
        }
        return text.ToString();
    }
}
