namespace RacingGame.Controls;

public sealed record ProfileIssue(string Message, ControlAction? Action = null);

public static class ProfileValidation
{
    public static IReadOnlyList<ProfileIssue> Validate(ControlProfile profile, IReadOnlyList<ControlDevice>? devices = null)
    {
        List<ProfileIssue> issues = [];
        if (profile.Version != ControlProfile.CurrentVersion || profile.Id == Guid.Empty)
            issues.Add(new("La version ou l’identifiant du profil est invalide."));
        if (string.IsNullOrWhiteSpace(profile.Name))
            issues.Add(new("Indiquez un nom pour le profil."));
        if (!Enum.IsDefined(profile.Transmission) || !Enum.IsDefined(profile.Clutch))
            issues.Add(new("Sélectionnez un mode de transmission et d’embrayage valide."));
        if (!float.IsFinite(profile.WheelRotationRangeDegrees) || profile.WheelRotationRangeDegrees is < 180f or > 2880f)
            issues.Add(new("La rotation totale du volant doit être comprise entre 180° et 2880°."));

        ValidateForceFeedback(profile.Ffb, issues);
        if (profile.Bindings is null)
        {
            issues.Add(new("Les affectations du profil sont manquantes."));
            return issues;
        }

        var actions = new HashSet<ControlAction>();
        List<AssignedInput> inputs = [];
        foreach (ActionBindings? row in profile.Bindings)
        {
            if (row is null || ControlCatalog.TryGet(row.Action) is not { } definition)
            {
                issues.Add(new("Une affectation utilise une action inconnue."));
                continue;
            }
            if (!actions.Add(row.Action))
            {
                issues.Add(new($"{definition.Label} possède plusieurs lignes d’affectation.", row.Action));
                continue;
            }
            if (row.Axis is { } axis)
            {
                if (!definition.AcceptsAxis || !ValidIdentity(axis.Device) || axis.Code < 0 ||
                    DeviceIdentity.Same(axis.Device.Backend, DeviceIdentity.KeyboardBackend))
                    issues.Add(new($"L’axe affecté à « {definition.Label} » est invalide.", row.Action));
                else
                {
                    InputElement? element = ValidateInput(axis.Device, InputKind.Axis, axis.Code, definition);
                    AxisCalibrationKind required = row.Action.Kind == ControlActionKind.Steering
                        ? AxisCalibrationKind.Steering : AxisCalibrationKind.Pedal;
                    string? error = axis.Calibration?.Kind == required
                        ? axis.Calibration.Validate(element) : "Le type de calibration de cet axe est incorrect.";
                    if (error is not null) issues.Add(new($"{definition.Label} — {error}", row.Action));
                }
            }
            ValidateDigital(row.Primary, definition);
            ValidateDigital(row.Secondary, definition);
        }
        return issues;

        void ValidateDigital(DigitalBinding? digital, ControlActionDefinition definition)
        {
            if (digital is null) return;
            if (!definition.AcceptsDigital || !ValidIdentity(digital.Device) || digital.Code < 0 ||
                !Enum.IsDefined(digital.Behavior) || digital.Kind == InputKind.Key && digital.Code == 0)
            {
                issues.Add(new($"L’affectation numérique de « {definition.Label} » est invalide.", definition.Action));
                return;
            }
            if (digital.Behavior == DigitalBehavior.Held &&
                (digital.Kind == InputKind.Key || definition.Action.Kind is not (ControlActionKind.Gear or ControlActionKind.Reverse)))
            {
                issues.Add(new($"« {definition.Label} » attend une commande à l’appui. Le mode maintenu est réservé aux crans de boîte en H.", definition.Action));
                return;
            }
            ValidateInput(digital.Device, digital.Kind, digital.Code, definition);
        }

        InputElement? ValidateInput(DeviceIdentity identity, InputKind kind, int code, ControlActionDefinition definition)
        {
            ControlDevice? device = devices is null ? null : DeviceMatcher.Resolve(identity, devices).Device;
            var elementId = new InputElementId(kind, code);
            DeviceIdentity assigned = device?.Identity ?? identity;
            foreach (AssignedInput other in inputs)
            {
                if (other.Element != elementId || !assigned.ReferencesSameDevice(other.Device) ||
                    !ControlCatalog.Conflicts(definition, other.Definition)) continue;
                string message = definition.Action == other.Definition.Action
                    ? $"« {definition.Label} » utilise deux fois la même entrée."
                    : $"« {definition.Label} » et « {other.Definition.Label} » utilisent la même entrée sur {assigned.Name}.";
                issues.Add(new(message, definition.Action));
            }
            inputs.Add(new(assigned, elementId, definition));

            // A disconnected or unresolved device can remain part of a valid saved profile.
            // Keyboard descriptors may advertise a key only when first seen.
            if (device is null || !device.IsAvailable || kind == InputKind.Key) return null;
            InputElement? element = device.Inputs.FirstOrDefault(input => input.Id == elementId);
            if (element is null)
                issues.Add(new($"{definition.Label} — entrée {code} indisponible sur {device.Identity.Name}.", definition.Action));
            return element;
        }
    }

    public static string? Validate(ProfileLibrary library)
    {
        if (library.Version != ProfileLibrary.CurrentVersion)
            return $"Version de bibliothèque de profils inconnue ({library.Version}).";
        if (library.Profiles is not { Count: > 0 })
            return "La bibliothèque doit contenir au moins un profil.";
        var ids = new HashSet<Guid>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ControlProfile? profile in library.Profiles)
        {
            if (profile is null) return "Un profil est manquant.";
            if (Validate(profile).FirstOrDefault() is { } issue) return $"{profile.Name} — {issue.Message}";
            if (!ids.Add(profile.Id) || !names.Add(profile.Name.Trim()))
                return $"Le profil « {profile.Name} » existe déjà.";
        }
        return ids.Contains(library.ActiveProfileId) ? null : "Le profil actif est introuvable.";
    }

    private static void ValidateForceFeedback(ProfileFfb? ffb, List<ProfileIssue> issues)
    {
        if (ffb is null || !Enum.IsDefined(ffb.Mode) || ffb.Gain is < 0 or > 100 || ffb.Settings is null)
        {
            issues.Add(new("Les réglages du retour de force sont invalides."));
            return;
        }
        if ((ffb.Mode == FfbMode.DirectInput || ffb.Device is not null || ffb.ActuatorCode.HasValue) &&
            (!ValidIdentity(ffb.Device) || DeviceIdentity.Same(ffb.Device!.Backend, DeviceIdentity.KeyboardBackend) ||
                ffb.ActuatorCode < 0))
            issues.Add(new("Sélectionnez un périphérique de retour de force valide."));
        try
        {
            ffb.Settings.Validate();
        }
        catch (ArgumentOutOfRangeException)
        {
            issues.Add(new("Un réglage avancé du retour de force se trouve hors de sa plage autorisée."));
        }
    }

    private static bool ValidIdentity(DeviceIdentity? identity) => identity is not null &&
        !string.IsNullOrWhiteSpace(identity.Backend) && !string.IsNullOrWhiteSpace(identity.Name) &&
        !string.IsNullOrWhiteSpace(identity.InstanceId);

    private readonly record struct AssignedInput(DeviceIdentity Device, InputElementId Element, ControlActionDefinition Definition);
}
