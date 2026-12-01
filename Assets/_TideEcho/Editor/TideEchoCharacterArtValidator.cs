#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TideEcho.EditorTools
{
    public static class TideEchoCharacterArtValidator
    {
        private const string FullBodyRoot = "Assets/_TideEcho/Art/CharacterFullBody";
        private static readonly string[] Directions = { "down", "left", "right", "up" };

        private sealed class CharacterArtSpec
        {
            public readonly string CharacterId;
            public readonly string[] LowerActions;
            public readonly string[] UpperActions;
            public readonly string[] FullBodyAliases;

            public CharacterArtSpec(string characterId, string[] lowerActions, string[] upperActions, string[] fullBodyAliases = null)
            {
                CharacterId = characterId;
                LowerActions = lowerActions;
                UpperActions = upperActions;
                FullBodyAliases = fullBodyAliases ?? new string[0];
            }
        }

        private static readonly CharacterArtSpec[] Specs =
        {
            new CharacterArtSpec(
                "sumito_kaibara",
                new[] { "idle", "walk", "run" },
                new[] { "neutral", "interact", "flashlight", "camera_aim", "camera_shot_flash", "melee_attack", "relic_cast", "hurt" }),
            new CharacterArtSpec(
                "ruri_nanase",
                new[] { "idle", "walk", "run" },
                new[] { "neutral", "interact", "camera_aim", "camera_shot", "camera_flash", "hurt" }),
            new CharacterArtSpec(
                "echo_ruri",
                new[] { "float_idle", "drift_move", "phase_dash" },
                new[] { "neutral", "reach_interact", "echo_attack", "hurt_distort", "dissolve" },
                new[] { "idle", "walk", "run", "interact" }),
            new CharacterArtSpec(
                "wataru_nanase",
                new[] { "idle", "walk", "run" },
                new[] { "neutral", "interact", "attack", "echo_assist", "hurt" }),
            new CharacterArtSpec(
                "renji_kuga",
                new[] { "idle", "walk", "run" },
                new[] { "neutral", "interact", "attack", "guard", "signal_command" }),
            new CharacterArtSpec(
                "nagi_shiraishi",
                new[] { "idle", "walk", "run" },
                new[] { "neutral", "interact", "examine", "heal_aid", "hurt" }),
            new CharacterArtSpec(
                "masago_mido",
                new[] { "idle", "walk", "run" },
                new[] { "neutral", "interact", "gesture", "ritual_bell", "hurt" }),
        };

        [MenuItem("Tide Echo/Validate Character Full Body Art")]
        public static void ValidateCharacterCompositeArt()
        {
            int errors = RunValidation();
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(errors == 0 ? 0 : 1);
            }
        }

        public static int RunValidation()
        {
            var errors = new List<string>();

            foreach (var spec in Specs)
            {
                ValidateFullBody(spec, errors);
            }

            if (errors.Count == 0)
            {
                Debug.Log("[Tide Echo][CharacterArtValidation] Character full-body art validation passed for all character specs.");
            }
            else
            {
                foreach (string error in errors) Debug.LogError("[Tide Echo][CharacterArtValidation] " + error);
            }

            return errors.Count;
        }

        private static void ValidateFullBody(CharacterArtSpec spec, List<string> errors)
        {
            var actions = spec.LowerActions
                .Concat(spec.UpperActions)
                .Concat(spec.FullBodyAliases)
                .Distinct()
                .ToArray();

            foreach (string action in actions)
            {
                foreach (string direction in Directions)
                {
                    string folder = FullBodyRoot + "/" + spec.CharacterId + "/" + action + "/" + direction;
                    if (!AssetDatabase.IsValidFolder(folder))
                    {
                        errors.Add("Missing full-body folder: " + folder);
                        continue;
                    }

                    string[] files = Directory.GetFiles(folder, "*.png");
                    if (files.Length == 0)
                    {
                        errors.Add(folder + " should contain full-body png frames, found 0.");
                    }

                    var invalidNames = files
                        .Select(Path.GetFileNameWithoutExtension)
                        .Where(name => !name.StartsWith(spec.CharacterId + "_full_" + action + "_" + direction + "_"))
                        .ToArray();
                    foreach (string invalidName in invalidNames)
                    {
                        errors.Add(folder + " contains non-standard full-body frame name: " + invalidName);
                    }
                }
            }
        }

    }
}
#endif
