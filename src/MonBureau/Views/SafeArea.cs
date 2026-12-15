using System.Windows;

namespace MonBureau.Views;

/// <summary>
/// Zone confortable à regarder sur un écran ultra-large : un 16:9 au centre de l'écran.
/// Les éléments importants (boutons, infos, barre) restent dedans.
/// </summary>
public static class SafeArea
{
    /// <summary>Marge à gauche et à droite pour rester dans la zone centrale, plus <paramref name="extra"/>.</summary>
    public static double Side(double extra = 0)
    {
        double w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight;
        return Math.Max(0, (w - h * 16 / 9) / 2) + extra;
    }

    /// <summary>Largeur de la zone centrale.</summary>
    public static double Width => SystemParameters.PrimaryScreenWidth - 2 * Side();
}
