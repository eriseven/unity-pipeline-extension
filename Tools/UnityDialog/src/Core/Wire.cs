using System.Text.Json.Serialization;

namespace Upe.Dialogs;

// These bytes are part of the token protocol. Never apply the Web naming policy here.
internal sealed record Claims(Target Target, long Time, string Fingerprint);
internal sealed record FingerprintInput(string Identity, string Owner, string Title, string Message, Button[] Buttons);

[JsonSerializable(typeof(Claims))]
[JsonSerializable(typeof(FingerprintInput))]
internal partial class TokenJson : JsonSerializerContext;

public sealed record ErrorResponse(int SchemaVersion, string Status, string Code, bool? Dispatched, bool Verified);
public sealed record DoctorResponse(int SchemaVersion, string Status, string Platform, string? Version,
    string Architecture, string Backend, bool Interactive, string Access);
public sealed record DeniedResponse(int SchemaVersion, string Status, string Code, bool Dispatched, bool Verified,
    string Platform, string? Version, string Architecture, string Backend, bool Interactive, string Access, string Remediation);
public sealed record Observed(bool PreviousClosed, string? NextDialogId);
public sealed record AnswerResponse(int SchemaVersion, string Status, string Code, bool Dispatched, bool Verified,
    Observed Observed, string NextAction);
public sealed record TargetInfo(int Pid, string Session);
public sealed record ListResponse(int SchemaVersion, string Status, string Backend, string Coverage, Dialog[] Dialogs,
    TargetInfo Target);

[JsonSourceGenerationOptions(System.Text.Json.JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ErrorResponse))]
[JsonSerializable(typeof(DoctorResponse))]
[JsonSerializable(typeof(DeniedResponse))]
[JsonSerializable(typeof(AnswerResponse))]
[JsonSerializable(typeof(ListResponse))]
public partial class WebJson : JsonSerializerContext;
