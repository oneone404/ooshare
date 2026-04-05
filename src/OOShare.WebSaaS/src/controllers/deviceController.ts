import prisma from '../config/db';

export const getMyDevices = async (req: any, res: any) => {
  try {
    // Chỉ lấy ra đúng những cái LD mà Tài khoản này được cấp phát
    const allowedDevices = await prisma.device.findMany({
      where: { userId: req.user.id }
    });
    res.json(allowedDevices);
  } catch (err: any) {
    res.status(500).json({ error: err.message });
  }
};
