// Windows x64, .NET Framework 4.8
// Build with PowerShell from the directory containing kfa2.cs
// & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /unsafe /optimize+ /codepage:65001 kfa2.cs
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

internal static class Kfa2
{
    // Run one command and exit. The GPU controller maintains the lighting on its own.
    private static int Main(string[] args)
    {
        string command = args.Length == 1 ? args[0] : "";
        bool off = command.Equals("off", StringComparison.OrdinalIgnoreCase);
        uint color = 0;
        if (!off && (command.Length != 6 ||
            !uint.TryParse(command, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out color)))
        {
            Console.Error.WriteLine("kfa2.exe RRGGBB | kfa2.exe off");
            return 2;
        }

        try
        {
            // Serialize commands so concurrent processes cannot interleave RGB writes.
            using (var gate = new Mutex(false, @"Local\KFA2-2503-1522-RGB"))
            {
                try
                {
                    if (!gate.WaitOne(2000))
                        throw new InvalidOperationException("Інша команда ще виконується.");
                }
                catch (AbandonedMutexException) { /* The previous owner exited. This thread now owns the mutex. */ }
                try { Apply(color, off); }
                finally { gate.ReleaseMutex(); }
            }
            Console.WriteLine(off ? "off" : "#" + color.ToString("X6"));
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("KFA2: " + e.Message);
            return 1;
        }
    }

    // GALAX/KFA2 Ampere lighting protocol
    // https://gitlab.com/CalcProgrammer1/OpenRGB/-/merge_requests/2938
    private static void Apply(uint color, bool off)
    {
        IntPtr card = Nvidia.FindCard();
        // Check the lighting controller signature before writing any registers.
        if (Nvidia.Read(card, 0) != 0x30)
            throw new InvalidOperationException("Контролер підсвітки KFA2 не розпізнано.");

        // Registers 0x02 through 0x04 hold red, green and blue. The next two select the mode.
        // 00 01 turns the LEDs off. 00 20 selects a static color.
        byte[] desired = { (byte)(color >> 16), (byte)(color >> 8), (byte)color,
                           0, off ? (byte)0x01 : (byte)0x20 };
        for (int i = 0; i < desired.Length; ++i)
            Nvidia.Write(card, (byte)(2 + i), desired[i]);

        Verify(card, desired, "Контролер не підтвердив зміну підсвітки. Збереження скасовано.");

        // Even a matching live setting may be temporary. Save it once after verification.
        Nvidia.SaveLighting(card);
        Thread.Sleep(200);
        Verify(card, desired, "Після команди збереження стан підсвітки не збігається із заданим.");
    }

    private static void Verify(IntPtr card, byte[] desired, string message)
    {
        // Give the controller time to apply the change. Retry reads only.
        for (int attempt = 0; attempt < 3; ++attempt)
        {
            Thread.Sleep(30);
            int i = 0;
            while (i < desired.Length && Nvidia.Read(card, (byte)(2 + i)) == desired[i])
                ++i;
            if (i == desired.Length) return;
        }
        throw new InvalidOperationException(message);
    }
}

internal static unsafe class Nvidia
{
    // Load NVAPI from the Windows system directory only.
    [DllImport("nvapi64.dll", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr nvapi_QueryInterface(uint id);

    private static T Function<T>(uint id) where T : class
    {
        IntPtr p = nvapi_QueryInterface(id);
        if (p == IntPtr.Zero)
            throw new InvalidOperationException("У драйвері NVIDIA відсутня потрібна функція NVAPI.");
        return Marshal.GetDelegateForFunctionPointer<T>(p);
    }

    // Keep the field order and sizes of NV_I2C_INFO_V3, including the fields
    // that remain zero on this controller.
    // https://docs.nvidia.com/nvapi/structNV__I2C__INFO__V3.html
    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    private struct I2C
    {
        public uint version, displayMask;
        public byte ddc, address;
        public byte* reg;
        public uint regSize;
        public byte* data;
        public uint size, speed, khz;
        public byte port;
        public uint usePort;
    }

    private delegate int Init();
    private delegate int EnumCards(IntPtr* cards, out uint count);
    private delegate int Identify(IntPtr gpu, out uint id, out uint sub, out uint rev, out uint ext);
    private delegate int Transfer(IntPtr gpu, ref I2C request, uint* extra);

    // Resolve the I2C entry points once after initializing NVAPI.
    private static Transfer readI2c, writeI2c;

    private static void Check(int status, string operation)
    {
        if (status != 0)
            throw new InvalidOperationException(operation + " (NVAPI " + status + ")");
    }

    internal static IntPtr FindCard()
    {
        Check(Function<Init>(0x0150E828)(), "NvAPI_Initialize");
        IntPtr* cards = stackalloc IntPtr[64];
        uint count;
        Check(Function<EnumCards>(0xE5AC921F)(cards, out count), "NvAPI_EnumPhysicalGPUs");
        var identify = Function<Identify>(0x2DDFB66E);
        IntPtr found = IntPtr.Zero;
        for (int i = 0; i < count; ++i)
        {
            uint id, sub, rev, ext;
            Check(identify(cards[i], out id, out sub, out rev, out ext), "NvAPI_GPU_GetPCIIdentifiers");
            // Restrict writes to the tested PCI device and subsystem IDs.
            if (id != 0x250310DE || sub != 0x152210DE) continue;
            if (found != IntPtr.Zero)
                throw new InvalidOperationException("Знайдено кілька однакових відеокарт.");
            found = cards[i];
        }
        if (found == IntPtr.Zero)
            throw new InvalidOperationException("KFA2 RTX 3060 12 GB (2503/1522) не знайдено.");
        readI2c = Function<Transfer>(0x4D7B0709);
        writeI2c = Function<Transfer>(0x283AC65A);
        return found;
    }

    internal static byte Read(IntPtr gpu, byte reg)
    {
        return Exchange(gpu, reg, 0, false);
    }

    internal static void Write(IntPtr gpu, byte reg, byte value)
    {
        if (reg < 2 || reg > 6) throw new ArgumentOutOfRangeException("reg");
        Exchange(gpu, reg, value, true);
    }

    internal static void SaveLighting(IntPtr gpu)
    {
        // Writing 0x5A to register 0x08 saves the lighting profile on the controller.
        try { Exchange(gpu, 0x08, 0x5A, true); }
        catch (InvalidOperationException e)
        {
            throw new InvalidOperationException("Не вдалося зберегти підсвітку в пам’яті контролера. " + e.Message, e);
        }
    }

    private static byte Exchange(IntPtr gpu, byte reg, byte value, bool write)
    {
        I2C request = new I2C();
        request.version = 0x30000u | (uint)sizeof(I2C);
        request.address = 0x23 << 1; // NVAPI expects the 7-bit address shifted left by one bit.
        request.reg = &reg;
        request.regSize = 1;
        request.data = &value;
        request.size = 1;
        request.speed = 0xFFFF;
        request.khz = 4; // NVAPI_I2C_SPEED_100KHZ
        request.port = 1;
        request.usePort = 1;
        uint* extra = stackalloc uint[2];
        extra[0] = 1;
        extra[1] = 0;
        var transfer = write ? writeI2c : readI2c;
        Check(transfer(gpu, ref request, extra), write ? "NvAPI_I2CWriteEx" : "NvAPI_I2CReadEx");
        return value;
    }
}
