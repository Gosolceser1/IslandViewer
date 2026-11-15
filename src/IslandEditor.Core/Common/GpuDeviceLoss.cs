using System;
using System.Collections.Generic;
using System.Globalization;

namespace IslandEditor.Core.Common;

public static class GpuDeviceLoss
{
	public const int DeviceRemoved = -2005270523;

	public const int DeviceHung = -2005270522;

	public const int DeviceReset = -2005270521;

	public const int DriverInternalError = -2005270496;

	public static bool IsDeviceLossCode(int hresult)
	{
		if ((uint)(hresult - -2005270523) <= 2u || hresult == -2005270496)
		{
			return true;
		}
		return false;
	}

	public static int? FindDeviceLossCode(Exception exception, Func<Exception, int?>? resultCodeOf = null)
	{
		Stack<Exception> stack = new Stack<Exception>();
		stack.Push(exception);
		int num = 0;
		while (stack.Count > 0 && num++ < 64)
		{
			Exception ex = stack.Pop();
			int? num2 = resultCodeOf?.Invoke(ex);
			if (num2.HasValue)
			{
				int valueOrDefault = num2.GetValueOrDefault();
				if (IsDeviceLossCode(valueOrDefault))
				{
					return valueOrDefault;
				}
			}
			if (IsDeviceLossCode(ex.HResult))
			{
				return ex.HResult;
			}
			if (ex is AggregateException ex2)
			{
				foreach (Exception innerException2 in ex2.InnerExceptions)
				{
					stack.Push(innerException2);
				}
			}
			else
			{
				Exception innerException = ex.InnerException;
				if (innerException != null)
				{
					stack.Push(innerException);
				}
			}
		}
		return null;
	}

	public static int? Resolve(int? exceptionCode, int? deviceRemovedReason)
	{
		return (deviceRemovedReason.HasValue && deviceRemovedReason.GetValueOrDefault() < 0) ? deviceRemovedReason : exceptionCode;
	}

	public static string Describe(int hresult)
	{
		if (1 == 0)
		{
		}
		string text = hresult switch
		{
			0 => "S_OK", 
			-2005270523 => "DXGI_ERROR_DEVICE_REMOVED", 
			-2005270522 => "DXGI_ERROR_DEVICE_HUNG", 
			-2005270521 => "DXGI_ERROR_DEVICE_RESET", 
			-2005270496 => "DXGI_ERROR_DRIVER_INTERNAL_ERROR", 
			_ => null, 
		};
		if (1 == 0)
		{
		}
		string text2 = text;
		uint num = (uint)hresult;
		string text3 = "0x" + num.ToString("X8", CultureInfo.InvariantCulture);
		return (text2 == null) ? text3 : (text2 + " (" + text3 + ")");
	}
}
