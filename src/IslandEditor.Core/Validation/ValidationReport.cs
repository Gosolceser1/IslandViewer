using System.Collections.Generic;
using System.Linq;
using System.Text;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Validation;

public sealed class ValidationReport
{
	public List<ValidationMessage> Messages { get; } = new List<ValidationMessage>();

	public bool HasErrors => Messages.Any((ValidationMessage m) => m.Severity == ValidationSeverity.Error);

	public int ErrorCount => Messages.Count((ValidationMessage m) => m.Severity == ValidationSeverity.Error);

	public int WarningCount => Messages.Count((ValidationMessage m) => m.Severity == ValidationSeverity.Warning);

	public int InfoCount => Messages.Count((ValidationMessage m) => m.Severity == ValidationSeverity.Info);

	public void Add(ValidationSeverity severity, string code, string message, string? relatedFile = null, ValidationLocation? location = null)
	{
		Messages.Add(new ValidationMessage
		{
			Severity = severity,
			Code = code,
			Message = message,
			RelatedFile = relatedFile,
			Location = location
		});
	}

	public void MergeFrom(ValidationReport? other)
	{
		if (other == null)
		{
			return;
		}
		foreach (ValidationMessage message in other.Messages)
		{
			Messages.Add(message);
		}
	}

	public string ToDisplayText()
	{
		if (Messages.Count == 0)
		{
			return TextCatalog.T("No validation messages.");
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine(TextCatalog.F($"Erreurs : {ErrorCount} | Warnings : {WarningCount} | Infos : {InfoCount}"));
		stringBuilder.AppendLine(new string('-', 72));
		foreach (ValidationMessage item in from m in Messages
			orderby m.Severity descending, m.Code, m.RelatedFile
			select m)
		{
			stringBuilder.AppendLine(item.ToString());
		}
		return stringBuilder.ToString();
	}
}
