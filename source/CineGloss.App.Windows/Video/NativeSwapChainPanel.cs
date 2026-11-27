using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Controls;
using Windows.Win32.Graphics.Dxgi;

namespace CineGloss.App.Windows.Video;

internal static class NativeSwapChainPanel
{
    private static readonly Guid SwapChainPanelNativeId = new("63aad0b8-7c24-40ff-85a8-640d944cc325");

    public static unsafe void SetSwapChain(SwapChainPanel panel, nint swapChain)
    {
        var panelPointer = ((WinRT.IWinRTObject)panel).NativeObject.ThisPtr;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(panelPointer, in SwapChainPanelNativeId, out var native));
        try
        {
            var setSwapChain = (delegate* unmanaged[Stdcall]<nint, nint, int>)(*(nint**)native)[3];
            Marshal.ThrowExceptionForHR(setSwapChain(native, swapChain));
        }
        finally { Marshal.Release(native); }
    }

    public static unsafe void SetInverseScale(nint swapChain, float scaleX, float scaleY)
    {
        var interfaceId = typeof(IDXGISwapChain2).GUID;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(swapChain, in interfaceId, out var native));
        try
        {
            var matrix = new DXGI_MATRIX_3X2_F { _11 = 1 / scaleX, _22 = 1 / scaleY };
            ((IDXGISwapChain2*)native)->SetMatrixTransform(in matrix);
        }
        finally { Marshal.Release(native); }
    }
}
