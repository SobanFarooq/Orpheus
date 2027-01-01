# Regenerate the embedded bytecode with the Windows system HLSL compiler.
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class GlassCompiler {
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface Blob {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] UIntPtr GetBufferSize();
    }
    [DllImport("d3dcompiler_47.dll")]
    static extern int D3DCompile(byte[] src, UIntPtr size, string name, IntPtr defines, IntPtr include,
        string entry, string target, uint flags, uint flags2, out Blob code, out Blob errors);
    public static byte[] Compile(byte[] src) {
        Blob code, errors;
        int hr = D3DCompile(src,(UIntPtr)src.Length,"Glass.hlsl",IntPtr.Zero,IntPtr.Zero,
            "main","ps_2_0",0,0,out code,out errors);
        if(hr < 0) throw new Exception(errors == null ? hr.ToString() : Marshal.PtrToStringAnsi(errors.GetBufferPointer()));
        byte[] bytes = new byte[(int)code.GetBufferSize()];
        Marshal.Copy(code.GetBufferPointer(),bytes,0,bytes.Length);
        return bytes;
    }
}
"@
$source = [IO.File]::ReadAllBytes("$PSScriptRoot/Glass.hlsl")
[IO.File]::WriteAllBytes("$PSScriptRoot/Glass.ps", [GlassCompiler]::Compile($source))
