using HostPC.Core.Interfaces;

namespace HostPC.Input.Services;

public class DefaultCoordinateMapper : ICoordinateMapper
{
    public (int x, int y) Map(double uiX, double uiY, int uiWidth, int uiHeight, int adbWidth, int adbHeight)
    {
        // Chuyen doi toa do tu UI ve Android dựa trên tỉ lệ khung hình
        if (uiWidth <= 0 || uiHeight <= 0) return (0, 0);

        int adbX = (int)(uiX * adbWidth / uiWidth);
        int adbY = (int)(uiY * adbHeight / uiHeight);
        
        return (adbX, adbY);
    }
}
