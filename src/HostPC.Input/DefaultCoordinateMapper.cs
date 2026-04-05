using HostPC.Core.Interfaces;

namespace HostPC.Input;

public class DefaultCoordinateMapper : ICoordinateMapper
{
    public (int x, int y) Map(
        double sourceX, double sourceY,
        int sourceWidth, int sourceHeight,
        int targetWidth, int targetHeight)
    {
        // Chuyen sang pixel thuc
        double ratioX = (double)targetWidth / sourceWidth;
        double ratioY = (double)targetHeight / sourceHeight;

        int finalX = (int)(sourceX * ratioX);
        int finalY = (int)(sourceY * ratioY);

        // Dam bao toa do nam trong LDPlayer
        finalX = Math.Clamp(finalX, 0, targetWidth);
        finalY = Math.Clamp(finalY, 0, targetHeight);

        return (finalX, finalY);
    }
}
