namespace IslandEditor.Core.Common;

public sealed class Result
{
	public bool IsSuccess { get; private init; }

	public string? Error { get; private init; }

	public static Result Success()
	{
		return new Result
		{
			IsSuccess = true
		};
	}

	public static Result Failure(string error)
	{
		return new Result
		{
			IsSuccess = false,
			Error = error
		};
	}
}
