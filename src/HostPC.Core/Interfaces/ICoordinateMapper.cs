namespace HostPC.Core.Interfaces;

/// <summary>
/// Mapper toa do tu preview/client resolution sang LD resolution.
/// </summary>
public interface ICoordinateMapper
{
    /// <summary>
    /// Map toa do tu source resolution sang LD resolution.
    /// </summary>
    /// <param name="sourceX">Toa do X trong source (preview/client).</param>
    /// <param name="sourceY">Toa do Y trong source (preview/client).</param>
    /// <param name="sourceWidth">Chieu rong source.</param>
    /// <param name="sourceHeight">Chieu cao source.</param>
    /// <param name="targetWidth">Chieu rong LD thuc te.</param>
    /// <param name="targetHeight">Chieu cao LD thuc te.</param>
    /// <returns>Toa do (x, y) da map sang LD.</returns>
    (int x, int y) Map(
        double sourceX, double sourceY,
        int sourceWidth, int sourceHeight,
        int targetWidth, int targetHeight);
}
