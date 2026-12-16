using System.Windows;

namespace MonBureau.Views;

/// <summary>
/// Ce qui dépend de l'écran : la zone confortable à regarder (un 16:9 au centre d'un écran ultra-large,
/// tout l'écran sinon) et l'échelle des grands éléments (heure, menu de jeux) sur les petits écrans.
/// Tout est en unités WPF : la mise à l'échelle de Windows (125 %, 150 %…) est déjà comprise.
/// </summary>
public static class SafeArea
{
    /// <summary>Hauteur d'écran pour laquelle les grands éléments ont leur taille normale.</summary>
    private const double ReferenceHeight = 1300;

    /// <summary>Marge à gauche et à droite pour rester dans la zone centrale, plus <paramref name="extra"/>.</summary>
    public static double Side(double extra = 0)
    {
        double w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight;
        return Math.Max(0, (w - h * 16 / 9) / 2) + extra;
    }

    /// <summary>Largeur de la zone centrale.</summary>
    public static double Width => SystemParameters.PrimaryScreenWidth - 2 * Side();

    /// <summary>
    /// Réduction des grands éléments sur un petit écran : 1 sur un grand écran, jusqu'à 0,6 sur un écran
    /// d'environ 720 de haut (portable en 150 %, 1366×768…). Jamais d'agrandissement.
    /// </summary>
    public static double Fit
    {
        get
        {
            double h = SystemParameters.PrimaryScreenHeight;
            // Un écran très étroit (portrait, 4:3) compte aussi
            double w = SystemParameters.PrimaryScreenWidth * 9 / 16;
            return Math.Clamp(Math.Min(h, w) / ReferenceHeight, 0.6, 1);
        }
    }
}
