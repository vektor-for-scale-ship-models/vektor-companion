using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private readonly SemaphoreSlim _functionWriteLock = new(1, 1);

    private bool FunctionTransportReady(bool allowRouteDraft = false) =>
        !IsConfigurationLocked && IsVehicleReady && CanUseCurrentVehicleSession() && !_vehicleSessionSyncing &&
        !_parameterDownloadActive && Functions.IsSupported && !Functions.IsBusy &&
        (allowRouteDraft || !Routing.HasModifiedRoutes) &&
        !Parameters.IsWriting && !Parameters.IsBulkImporting && !VspParameters.HasPendingWrites &&
        !PwmParameters.HasPendingWrites && !Hardware.SerialManager.HasPendingChanges && !Hardware.Telemetry.IsBusy;

    private async Task<FunctionSyncResult> SyncFunctionSlotAsync(FunctionSyncRequest request)
    {
        await _functionWriteLock.WaitAsync();
        try
        {
            if (!FunctionTransportReady() || Routing.IsBusy)
                return new FunctionSyncResult(false, request.Before,
                    $"F{request.Number}: not sent — vehicle unavailable or another configuration operation is active.");

            if (Functions.ConfigurationError(request.Before, request.Desired) is { } errorKey)
                return new FunctionSyncResult(false, request.Before, UiLanguage.ResourceText(errorKey));
            var generation = Volatile.Read(ref _vehicleSessionGeneration);
            void CheckSession()
            {
                if (!IsCurrentVehicleSession(generation))
                    throw new OperationCanceledException("The vehicle session changed during function synchronization.");
            }

            Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncChecking");
            var actualBefore = await ReadFunctionConfigurationAsync(request.Number);
            CheckSession();
            if (actualBefore != request.Before)
            {
                return new FunctionSyncResult(false, actualBefore,
                    $"F{request.Number}: vehicle changed since the last synchronized readback. The editor was refreshed; retry the edit if still required.");
            }

            var navMode = request.Desired.Type == VektorFunctionProtocol.NavMode;
            var disabling = request.Desired.Enable == 0 && request.Desired == (actualBefore with { Enable = 0 });
            if (navMode && !disabling && await NavModeAssignmentErrorAsync(request.Number, generation) is { } navError)
                return new FunctionSyncResult(false, actualBefore, UiLanguage.ResourceText(navError));

            if (request.Desired.Enable == 1)
            {
                if (!await ConfirmVehicleFunctionInputRouteAsync(request.Number, requireRc: navMode || VektorFunctionProtocol.IsSequenceSwitch(request.Desired.Type)))
                    return new FunctionSyncResult(false, actualBefore,
                        $"F{request.Number}: cannot enable because its input route is missing or changed on the vehicle. Assign/refresh the input first.");
                CheckSession();
            }

            if (actualBefore == request.Desired)
                return new FunctionSyncResult(true, actualBefore, $"F{request.Number}: vehicle already matches the requested value.");

            var nonEnableChanged = actualBefore.Type != request.Desired.Type ||
                                   actualBefore.Mode != request.Desired.Mode ||
                                   actualBefore.Low != request.Desired.Low ||
                                   actualBefore.High != request.Desired.High;
            var writesStarted = false;
            try
            {
                if (!nonEnableChanged)
                {
                    Functions.SetSlotSyncStage(request.Number, request.Revision,
                        request.Desired.Enable == 1 ? "VfnSyncReenabling" : "VfnSyncDisabling");
                    writesStarted = true;
                    await WriteFunctionParameterAsync(VektorFunctionProtocol.Parameter(request.Number, "ENABLE"), request.Desired.Enable);
                    CheckSession();
                    Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncVerifying");
                    var confirmedEnableOnly = await ReadFunctionConfigurationAsync(request.Number);
                    CheckSession();
                    if (confirmedEnableOnly != request.Desired)
                        throw new IOException($"F{request.Number}: final function readback does not match the requested configuration.");
                    return new FunctionSyncResult(true, confirmedEnableOnly,
                        $"F{request.Number}: applied and verified.");
                }

                // Changing action, mode, or thresholds is fail-off. Disable before touching
                // behavior-affecting parameters and only restore the requested enable after
                // every changed field has been read back successfully.
                Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncDisabling");
                writesStarted = true;
                await WriteFunctionParameterAsync(VektorFunctionProtocol.Parameter(request.Number, "ENABLE"), 0);
                CheckSession();

                Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncApplying");
                foreach (var (name, value) in request.Desired.Parameters(includeEnable: false))
                    await WriteFunctionParameterAsync(name, value);
                CheckSession();

                Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncVerifying");
                var disabledReadback = await ReadFunctionConfigurationAsync(request.Number);
                CheckSession();
                if (disabledReadback.Type != request.Desired.Type || disabledReadback.Mode != request.Desired.Mode ||
                    disabledReadback.Low != request.Desired.Low || disabledReadback.High != request.Desired.High ||
                    disabledReadback.Enable != 0)
                    throw new IOException($"F{request.Number}: configuration readback differs before re-enable.");

                if (request.Desired.Enable == 1)
                {
                    if (!await ConfirmVehicleFunctionInputRouteAsync(request.Number, requireRc: navMode || VektorFunctionProtocol.IsSequenceSwitch(request.Desired.Type)))
                        throw new IOException($"F{request.Number}: input route is no longer confirmed; function remains disabled.");
                    if (navMode && await NavModeAssignmentErrorAsync(request.Number, generation) is { } enableError)
                        throw new IOException(UiLanguage.ResourceText(enableError));
                    CheckSession();
                    Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncReenabling");
                    await WriteFunctionParameterAsync(VektorFunctionProtocol.Parameter(request.Number, "ENABLE"), 1);
                    CheckSession();
                }

                Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncVerifying");
                var confirmed = await ReadFunctionConfigurationAsync(request.Number);
                CheckSession();
                if (confirmed != request.Desired)
                    throw new IOException($"F{request.Number}: final function readback does not match the requested configuration.");
                return new FunctionSyncResult(true, confirmed, $"F{request.Number}: applied and verified.");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception error)
            {
                var details = $"F{request.Number}: write failed — {error.Message}";
                if (!writesStarted)
                    return new FunctionSyncResult(false, actualBefore, details);

                // Never restore an enable after an interrupted behavioral update.
                Functions.SetSlotSyncStage(request.Number, request.Revision, "VfnSyncDisabling");
                try
                {
                    await _parameterService.WriteAsync(VektorFunctionProtocol.Parameter(request.Number, "ENABLE"), 0);
                    CheckSession();
                }
                catch (Exception disableError) when (disableError is not OperationCanceledException)
                {
                    details += $" Fail-off disable is unconfirmed: {disableError.Message}.";
                }

                try
                {
                    var recovered = await ReadFunctionConfigurationAsync(request.Number);
                    CheckSession();
                    return new FunctionSyncResult(false, recovered,
                        details + " Vehicle state was read back; retry with a deliberate new edit.");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception readbackError)
                {
                    return new FunctionSyncResult(false, actualBefore,
                        details + $" Recovery readback unavailable: {readbackError.Message}. Treat the function state as unknown until parameters are refreshed.",
                        ConfirmedKnown: false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            return new FunctionSyncResult(false, request.Before,
                $"F{request.Number}: synchronization canceled because the vehicle session changed.", ConfirmedKnown: false);
        }
        finally
        {
            _functionWriteLock.Release();
            UpdatePendingChanges();
        }
    }

    private async Task<FunctionTelemetrySyncResult> SyncFunctionTelemetryRateAsync(FunctionTelemetrySyncRequest request)
    {
        await _functionWriteLock.WaitAsync();
        try
        {
            if (!FunctionTransportReady() || Routing.IsBusy)
                return new FunctionTelemetrySyncResult(false, request.Before,
                    "VFN telemetry rate not sent — vehicle unavailable or another configuration operation is active.");
            if (request.Desired is < 0 or > 10)
                return new FunctionTelemetrySyncResult(false, request.Before, "VFN telemetry rate must be 0–10 Hz.");

            var generation = Volatile.Read(ref _vehicleSessionGeneration);
            var current = await ReadIntegerParameterAsync("VFN_TEL_HZ");
            if (!IsCurrentVehicleSession(generation))
                throw new OperationCanceledException();
            if (current != request.Before)
                return new FunctionTelemetrySyncResult(false, current,
                    "VFN telemetry rate changed on the vehicle. The editor was refreshed; retry if still required.");

            await WriteFunctionParameterAsync("VFN_TEL_HZ", request.Desired);
            if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
            var confirmed = await ReadIntegerParameterAsync("VFN_TEL_HZ");
            if (confirmed != request.Desired)
                return new FunctionTelemetrySyncResult(false, confirmed,
                    $"VFN telemetry rate read back {confirmed} Hz instead of {request.Desired} Hz.");
            return new FunctionTelemetrySyncResult(true, confirmed, "VFN telemetry rate applied and verified.");
        }
        catch (OperationCanceledException)
        {
            return new FunctionTelemetrySyncResult(false, request.Before,
                "VFN telemetry-rate synchronization canceled because the vehicle session changed.");
        }
        catch (Exception error)
        {
            var confirmed = request.Before;
            try { confirmed = await ReadIntegerParameterAsync("VFN_TEL_HZ"); } catch { }
            return new FunctionTelemetrySyncResult(false, confirmed, $"VFN telemetry-rate write failed — {error.Message}");
        }
        finally
        {
            _functionWriteLock.Release();
            UpdatePendingChanges();
        }
    }

    private async Task SyncFunctionRouteAsync(int number)
    {
        Functions.BeginRouteSync(number, "Input assignment queued");
        await _functionWriteLock.WaitAsync();
        try
        {
            if (!FunctionTransportReady(allowRouteDraft: true) || !Routing.HasVehicleSnapshot || Routing.IsBusy)
            {
                Functions.CompleteRouteSync(number, false,
                    $"F{number}: input route not sent — vehicle unavailable or another configuration operation is active.");
                return;
            }

            var generation = Volatile.Read(ref _vehicleSessionGeneration);
            void CheckSession()
            {
                if (!IsCurrentVehicleSession(generation))
                    throw new OperationCanceledException("Vehicle session changed during function route synchronization.");
            }

            var desired = Routing.GetFunctionRouteWrite(number);
            var before = Routing.VehicleRouteCodes(desired.Slot);
            var beforeFunction = Functions.VehicleConfiguration(number);
            Routing.BeginVehicleOperation($"Synchronizing F{number} input route");

            Functions.SetRouteSyncStage(number, "VfnSyncChecking");
            var preflightRoutes = await ReadRouteParametersAsync();
            var preflightByName = preflightRoutes.ToDictionary(p => p.Name, StringComparer.Ordinal);
            if (!preflightByName.TryGetValue($"RT{desired.Slot}_SRC", out var actualSourceParameter) ||
                !preflightByName.TryGetValue($"RT{desired.Slot}_DST", out var actualDestinationParameter))
                throw new IOException($"RT{desired.Slot}: preflight readback is incomplete.");
            var actualSource = (int)Math.Round(actualSourceParameter.Value);
            var actualDestination = (int)Math.Round(actualDestinationParameter.Value);
            var actualFunction = await ReadFunctionConfigurationAsync(number);
            CheckSession();

            var expectedFunctionRoutes = new List<(int Slot, int Source)>();
            for (var slot = 1; slot <= 32; slot++)
            {
                var baseline = Routing.VehicleRouteCodes(slot);
                if (baseline.Source != 0 && baseline.Destination == 200 + number)
                    expectedFunctionRoutes.Add((slot, baseline.Source));
            }
            var liveFunctionRoutes = FunctionInputRoutes(preflightByName, number);
            var functionRouteChanged = expectedFunctionRoutes.Count != liveFunctionRoutes.Count ||
                expectedFunctionRoutes.OrderBy(x => x.Slot).Zip(liveFunctionRoutes.OrderBy(x => x.Slot))
                    .Any(pair => pair.First != pair.Second);

            if (actualSource != before.Source || actualDestination != before.Destination || actualFunction != beforeFunction || functionRouteChanged)
            {
                Routing.AcceptFunctionRouteReadback(desired.Slot, actualSource, actualDestination,
                    $"RT{desired.Slot}: vehicle changed before function assignment");
                Functions.ReconcileVehicleConfiguration(number, actualFunction);
                Functions.CompleteRouteSync(number, false,
                    $"F{number}: vehicle changed since the last readback. Route and function state were refreshed; retry the assignment if still required.");
                return;
            }

            var desiredHasInput = desired.Source != 0 && desired.Destination == 200 + number;
            var navMode = beforeFunction.Type == VektorFunctionProtocol.NavMode;
            if ((navMode || VektorFunctionProtocol.IsSequenceSwitch(beforeFunction.Type)) && desiredHasInput && !VektorFunctionProtocol.IsRcSource(desired.Source))
                throw new InvalidOperationException(UiLanguage.ResourceText("VfnNavRouteRequired"));
            var restoreEnable = desiredHasInput && beforeFunction.Enable == 1;
            if (navMode && restoreEnable && Functions.ConfigurationError(beforeFunction, beforeFunction) is { } routeError)
                throw new InvalidOperationException(UiLanguage.ResourceText(routeError));
            var writesStarted = false;
            try
            {
                Functions.SetRouteSyncStage(number, "VfnSyncDisabling");
                writesStarted = true;
                await WriteFunctionParameterAsync(VektorFunctionProtocol.Parameter(number, "ENABLE"), 0);
                CheckSession();

                Functions.SetRouteSyncStage(number, "VfnSyncApplying");
                await WriteRouteParameterAsync($"RT{desired.Slot}_DST", 0);
                await WriteRouteParameterAsync($"RT{desired.Slot}_SRC", desired.Source);
                await WriteRouteParameterAsync($"RT{desired.Slot}_DST", desired.Destination);
                CheckSession();

                Functions.SetRouteSyncStage(number, "VfnSyncVerifying");
                var routeReadback = await ReadRouteParametersAsync();
                CheckSession();
                var routeByName = routeReadback.ToDictionary(p => p.Name, StringComparer.Ordinal);
                VerifyRouteReadback(routeByName, $"RT{desired.Slot}_SRC", desired.Source);
                VerifyRouteReadback(routeByName, $"RT{desired.Slot}_DST", desired.Destination);
                var confirmedSource = desired.Source;
                var confirmedDestination = desired.Destination;

                if (restoreEnable)
                {
                    if (!RouteReadbackHasFunctionInput(routeByName, number, requireRc: navMode || VektorFunctionProtocol.IsSequenceSwitch(beforeFunction.Type)))
                        throw new IOException($"F{number}: function input routing is missing or ambiguous after write; function remains disabled.");
                    if (navMode && await NavModeAssignmentErrorAsync(number, generation) is { } enableError)
                        throw new IOException(UiLanguage.ResourceText(enableError));
                    Functions.SetRouteSyncStage(number, "VfnSyncReenabling");
                    await WriteFunctionParameterAsync(VektorFunctionProtocol.Parameter(number, "ENABLE"), 1);
                    CheckSession();
                }

                Functions.SetRouteSyncStage(number, "VfnSyncVerifying");
                var confirmedFunction = await ReadFunctionConfigurationAsync(number);
                CheckSession();
                var expectedEnable = restoreEnable ? 1 : 0;
                if (confirmedFunction.Enable != expectedEnable)
                    throw new IOException($"F{number}: final enable readback mismatch after route change.");

                Routing.AcceptFunctionRouteReadback(desired.Slot, confirmedSource, confirmedDestination,
                    $"RT{desired.Slot}: function input applied and verified");
                Functions.ReconcileVehicleConfiguration(number, confirmedFunction);
                Functions.CompleteRouteSync(number, true,
                    desiredHasInput
                        ? $"F{number}: input route applied and verified."
                        : $"F{number}: input route removed and function left disabled.");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception error)
            {
                var details = $"F{number}: input-route write failed — {error.Message}";
                if (writesStarted)
                {
                    try { await _parameterService.WriteAsync(VektorFunctionProtocol.Parameter(number, "ENABLE"), 0); CheckSession(); }
                    catch (Exception disableError) when (disableError is not OperationCanceledException)
                    { details += $" Fail-off disable unconfirmed: {disableError.Message}."; }
                }

                try
                {
                    var confirmedSource = await ReadIntegerParameterAsync($"RT{desired.Slot}_SRC");
                    var confirmedDestination = await ReadIntegerParameterAsync($"RT{desired.Slot}_DST");
                    var confirmedFunction = await ReadFunctionConfigurationAsync(number);
                    CheckSession();
                    Routing.AcceptFunctionRouteReadback(desired.Slot, confirmedSource, confirmedDestination,
                        $"RT{desired.Slot}: reconciled after interrupted function assignment");
                    Functions.ReconcileVehicleConfiguration(number, confirmedFunction);
                    details += " Vehicle state was read back.";
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception readbackError)
                {
                    details += $" Recovery readback unavailable: {readbackError.Message}. Refresh parameters before operating.";
                    Routing.FailVehicleOperation(details);
                }
                Functions.CompleteRouteSync(number, false, details);
            }
        }
        catch (OperationCanceledException)
        {
            var details = $"F{number}: input assignment canceled because the vehicle session changed.";
            Routing.FailVehicleOperation(details);
            Functions.CompleteRouteSync(number, false, details);
        }
        catch (Exception error)
        {
            var details = $"F{number}: input assignment failed — {error.Message}";
            Routing.FailVehicleOperation(details);
            Functions.CompleteRouteSync(number, false, details);
        }
        finally
        {
            _functionWriteLock.Release();
            UpdatePendingChanges();
        }
    }

    private static IReadOnlyList<(int Slot, int Source)> FunctionInputRoutes(
        IReadOnlyDictionary<string, ReceivedParameter> parameters,
        int number)
    {
        var expectedDestination = 200 + number;
        var matches = new List<(int Slot, int Source)>();
        for (var slot = 1; slot <= 32; slot++)
        {
            if (!parameters.TryGetValue($"RT{slot}_SRC", out var source) ||
                !parameters.TryGetValue($"RT{slot}_DST", out var destination)) continue;
            if (Math.Abs(source.Value - Math.Round(source.Value)) > 0.01 ||
                Math.Abs(destination.Value - Math.Round(destination.Value)) > 0.01) continue;
            var sourceCode = (int)Math.Round(source.Value);
            if (sourceCode != 0 && (int)Math.Round(destination.Value) == expectedDestination)
                matches.Add((slot, sourceCode));
        }
        return matches;
    }

    private static bool RouteReadbackHasFunctionInput(
        IReadOnlyDictionary<string, ReceivedParameter> parameters,
        int number, bool requireRc)
    {
        var routes = FunctionInputRoutes(parameters, number);
        return routes.Count == 1 && (!requireRc || VektorFunctionProtocol.IsRcSource(routes[0].Source));
    }

    private async Task<string?> NavModeAssignmentErrorAsync(int number, int generation)
    {
        for (var slot = 1; slot <= VektorFunctionProtocol.SlotCount; slot++)
        {
            if (slot == number) continue;
            if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
            var type = await ReadIntegerParameterAsync(VektorFunctionProtocol.Parameter(slot, "TYPE"));
            if (VektorFunctionProtocol.IsNavigationSelector(type)) return "VfnNavConflict";
        }
        if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
        return null;
    }

    private async Task<bool> ConfirmVehicleFunctionInputRouteAsync(int number, bool requireRc)
    {
        if (!Routing.HasVehicleSnapshot) return false;
        var destination = 200 + number;
        var expected = new List<(int Slot, int Source)>();
        for (var slot = 1; slot <= 32; slot++)
        {
            var route = Routing.VehicleRouteCodes(slot);
            if (route.Source != 0 && route.Destination == destination)
                expected.Add((slot, route.Source));
        }
        if (expected.Count != 1 || (requireRc && !VektorFunctionProtocol.IsRcSource(expected[0].Source))) return false;

        // Enabling a function is safety-sensitive. Read the full RT table so an external
        // GCS cannot create a duplicate or move FUNCn.IN to another producer unnoticed.
        var live = (await ReadRouteParametersAsync()).ToDictionary(p => p.Name, StringComparer.Ordinal);
        var actual = FunctionInputRoutes(live, number);
        return actual.Count == 1 && actual[0].Slot == expected[0].Slot && actual[0].Source == expected[0].Source;
    }

    private async Task<FunctionConfiguration> ReadFunctionConfigurationAsync(int number)
    {
        return new FunctionConfiguration(number,
            await ReadIntegerParameterAsync(VektorFunctionProtocol.Parameter(number, "ENABLE")),
            await ReadIntegerParameterAsync(VektorFunctionProtocol.Parameter(number, "TYPE")),
            await ReadIntegerParameterAsync(VektorFunctionProtocol.Parameter(number, "MODE")),
            await ReadIntegerParameterAsync(VektorFunctionProtocol.Parameter(number, "LOW")),
            await ReadIntegerParameterAsync(VektorFunctionProtocol.Parameter(number, "HIGH")));
    }

    private async Task<int> ReadIntegerParameterAsync(string name)
    {
        var parameter = await _parameterService.ReadAsync(name);
        if (!double.IsFinite(parameter.Value) || Math.Abs(parameter.Value - Math.Round(parameter.Value)) > 0.01 ||
            parameter.Value < int.MinValue || parameter.Value > int.MaxValue)
            throw new IOException($"{name}: firmware returned invalid integer value {parameter.Value:G17}.");
        return (int)Math.Round(parameter.Value);
    }

    private async Task WriteFunctionParameterAsync(string name, int value)
    {
        if (!_parameterService.TryGet(name, out var previous))
            throw new IOException($"Missing typed parameter {name} in the synchronized vehicle snapshot.");
        if (MavlinkParameterCodec.Equivalent(previous.Value, value, previous.Type)) return;
        var confirmed = await _parameterService.WriteAsync(name, value);
        if (!MavlinkParameterCodec.Equivalent(confirmed.Value, value, confirmed.Type))
            throw new IOException($"{name}: firmware returned {confirmed.Value:G9} rather than {value}.");
        Parameters.Receive(confirmed);
        ChangeHistory.Record("Functions", name,
            MavlinkParameterCodec.Format(previous.Value, previous.Type),
            MavlinkParameterCodec.Format(confirmed.Value, confirmed.Type));
    }
}
