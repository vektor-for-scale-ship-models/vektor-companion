#if VEKTOR_DESKTOP_HOST
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.Services.Mcp;

internal sealed partial class McpTools
{
    private static readonly JsonSerializerOptions SequenceJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private static object SequenceSchema()
    {
        var integer = new { type = "integer" };
        var boolean = new { type = "boolean" };
        var trigger = new
        {
            type = new[] { "object", "null" }, additionalProperties = false,
            properties = new { kind = new { type = "string", @enum = new[] { "Input" } }, input = integer, rising = boolean,
                source = new { type = new[] { "string", "null" } }, low = integer, high = integer },
            required = new[] { "kind", "input", "rising", "source", "low", "high" }
        };
        return new
        {
            type = "object", additionalProperties = false,
            properties = new
            {
                expanded = boolean, telemetryHz = new { type = "integer", minimum = 0, maximum = 10 },
                sharedTrigger = trigger, sharedTriggerLow = integer, sharedTriggerHigh = integer,
                lanes = new
                {
                    type = "array", minItems = 16, maxItems = 16, description = "Exactly 16 lane records; array index 0 is lane 1. Unused lanes remain present.",
                    items = new
                    {
                        type = "object", additionalProperties = false,
                        properties = new
                        {
                            name = new { type = "string", maxLength = 12 }, enabled = boolean, independent = boolean,
                            autostart = boolean, repeat = boolean, trigger, triggerLow = integer, triggerHigh = integer,
                            output = new { type = "string", @enum = new[] { "Servo", "Binary" } }, idleValue = integer,
                            blocks = new
                            {
                                type = "array", maxItems = 32, items = new
                                {
                                    type = "object", additionalProperties = false,
                                    properties = new { kind = new { type = "string", @enum = new[] { "Set", "Ramp", "Wait" } },
                                        durationMs = new { type = "integer", minimum = 100, maximum = 60000 }, from = integer, to = integer,
                                        slot = new { type = "integer", minimum = 0, maximum = 256 } },
                                    required = new[] { "kind", "durationMs", "from", "to", "slot" }
                                }
                            }
                        },
                        required = new[] { "name", "enabled", "independent", "autostart", "repeat", "trigger", "triggerLow", "triggerHigh", "output", "idleValue", "blocks" }
                    }
                }
            },
            required = new[] { "expanded", "telemetryHz", "sharedTrigger", "sharedTriggerLow", "sharedTriggerHigh", "lanes" }
        };
    }

    private static JsonElement SequenceDocumentJson(SequencerDocument document) => JsonSerializer.SerializeToElement(new
    {
        document.Expanded, document.TelemetryHz, document.SharedTrigger, document.SharedTriggerLow, document.SharedTriggerHigh, document.Lanes
    }, SequenceJson);

    private string SequenceToken() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        model.Sequencer.McpDraftVersion + "|" + SequenceDocumentJson(model.Sequencer.Document).GetRawText())));

    private static SequencerDocument ParseSequence(JsonElement json)
    {
        CheckFields(json, "expanded", "telemetryHz", "sharedTrigger", "sharedTriggerLow", "sharedTriggerHigh", "lanes");
        void Trigger(JsonElement trigger)
        {
            if (trigger.ValueKind != JsonValueKind.Null) CheckFields(trigger, "kind", "input", "rising", "source", "low", "high");
        }
        Trigger(json.GetProperty("sharedTrigger"));
        var lanes = json.GetProperty("lanes");
        if (lanes.ValueKind != JsonValueKind.Array || lanes.GetArrayLength() != 16) throw new ArgumentException("The document must contain exactly 16 lane records.");
        var totalBlocks = 0;
        foreach (var lane in lanes.EnumerateArray())
        {
            CheckFields(lane, "name", "enabled", "independent", "autostart", "repeat", "trigger", "triggerLow", "triggerHigh", "output", "idleValue", "blocks");
            Trigger(lane.GetProperty("trigger"));
            var blocks = lane.GetProperty("blocks");
            if (blocks.ValueKind != JsonValueKind.Array || blocks.GetArrayLength() > 32) throw new ArgumentException("Each lane may contain at most 32 blocks.");
            totalBlocks += blocks.GetArrayLength();
            foreach (var block in blocks.EnumerateArray()) CheckFields(block, "kind", "durationMs", "from", "to", "slot");
        }
        if (totalBlocks > 256) throw new ArgumentException("The document may contain at most 256 blocks.");
        try { return json.Deserialize<SequencerDocument>(SequenceJson) ?? throw new ArgumentException("Invalid sequence document."); }
        catch (JsonException error) { throw new ArgumentException("Invalid sequence document: " + error.Message); }
    }

    private string[] SequenceErrors(SequencerDocument document)
    {
        var errors = new List<string>();
        try
        {
            if (document.Lanes.Any(lane => lane.Name is null)) throw new InvalidDataException("Lane names must be strings.");
            // Validate unused lanes too, so later expanding the workspace cannot reveal invalid stored data.
            VektorSequencerProtocol.Validate(document, SequencerCapabilities.Expanded);
            var caps = model.Sequencer.IsConnected ? model.Sequencer.Capabilities
                : document.Expanded ? SequencerCapabilities.Expanded : SequencerCapabilities.Light;
            VektorSequencerProtocol.Validate(document, caps);
            var used = new HashSet<int>();
            foreach (var lane in document.Lanes)
            {
                if (lane.Name is null) throw new InvalidDataException("Lane names must be strings.");
                foreach (var block in lane.Blocks)
                    if (block.Slot < 0 || block.Slot > caps.TotalBlocks || block.Slot > 0 && !used.Add(block.Slot))
                        throw new InvalidDataException("Block slots must be unique positive IDs within capacity, or 0 for automatic allocation.");
                ValidateInput(lane.Trigger);
            }
            ValidateInput(document.SharedTrigger);
            void ValidateInput(SequenceTrigger? trigger)
            {
                if (trigger is not null && (trigger.Input < 0 || trigger.Input > caps.InputCount || trigger.Source?.Length > 64))
                    throw new InvalidDataException("Trigger input exceeds capacity or source text exceeds 64 characters.");
            }
        }
        catch (InvalidDataException error) { errors.Add(error.Message); }
        return errors.ToArray();
    }

    private static object SequenceTiming(SequencerDocument document) => document.Lanes.Select((lane, index) => new
    {
        lane = index + 1, lane.Name, lane.Enabled, lane.Independent, lane.Repeat, lane.Autostart,
        blockCount = lane.Blocks.Count, durationMs = lane.Blocks.Sum(block => (long)block.DurationMs)
    }).ToArray();

    private object GetSequence()
    {
        var sequence = model.Sequencer;
        return new
        {
            capturedAt = DateTimeOffset.UtcNow, connectionState = model.ConnectionState.ToString(), draftToken = SequenceToken(),
            document = SequenceDocumentJson(sequence.Document), sequence.IsConnected, sequence.IsSupported, sequence.IsDirty,
            sequence.IsBusy, sequence.Capabilities, sequence.Fits, sequence.Revision,
            sequence.TelemetryStale, sequence.DocumentMatchesDevice,
            playback = sequence.IsConnected && sequence.TelemetryStale ? null : new { sequence.Powered, sequence.AnyRunning, sequence.SharedRunning },
            timing = SequenceTiming(sequence.Document),
            timedAction = new { sequence.TimedAction.IsSupported, sequence.TimedAction.IsBusy,
                sequence.TimedAction.IsDirty, draft = sequence.TimedAction.Draft,
                note = "Separate timed PWM action. Runtime execution is not reported by lane snapshots. Stage SEQ_PWM/IDLE/VALUE/MS/START through parameter tools for UI review." },
            note = "This is the local editor draft, not a fresh device read. Input 0 uses firmware trigger routing; nonzero inputs are offline preview inputs. Trigger wiring is edited separately in Router. Stale device playback is unknown."
        };
    }

    private object ValidateSequence(JsonElement args)
    {
        var document = args.TryGetProperty("document", out var json) ? ParseSequence(json) : model.Sequencer.Document;
        var errors = SequenceErrors(document);
        return new { valid = errors.Length == 0, errors, timing = SequenceTiming(document),
            note = "Validation checks document values and current device or offline capacity. It does not establish physical wiring or safe playback." };
    }

    private object StageSequence(JsonElement args)
    {
        var sequence = model.Sequencer;
        if (sequence.IsBusy || sequence.AnyRunning || model.Parameters.IsWriting || model.Parameters.IsDownloading || model.Parameters.IsBulkImporting || model.Routing.IsBusy)
            throw new InvalidOperationException("Wait for idle configuration operations and stop sequence playback in the UI before staging.");
        if (model.ConnectionState != VehicleConnectionState.Disconnected && (!model.CanEditVehicleConfiguration || !sequence.IsConnected || !sequence.IsSupported))
            throw new InvalidOperationException("Connected staging requires a ready, unlocked vehicle with supported sequencer firmware.");
        if (Text(args, "expected_draft_token") != SequenceToken()) throw new InvalidOperationException("Sequence draft changed. Read get_sequence again before staging.");
        if (!args.TryGetProperty("document", out var json)) throw new ArgumentException("document is required.");
        var document = ParseSequence(json);
        var errors = SequenceErrors(document);
        if (errors.Length > 0) throw new ArgumentException(string.Join(" ", errors));
        sequence.StageMcpDocument(document);
        model.ReportStatus("MCP staged a sequence draft. Review in Sequencer; save and operate it in the UI.");
        return new { staged = true, writtenToDevice = false, reviewIn = "Sequencer", draftToken = SequenceToken(),
            document = SequenceDocumentJson(sequence.Document), timing = SequenceTiming(sequence.Document) };
    }
}
#endif
