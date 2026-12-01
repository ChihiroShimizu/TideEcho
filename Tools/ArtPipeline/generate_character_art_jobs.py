#!/usr/bin/env python3
import argparse
import json
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description="Generate character composite art production jobs.")
    parser.add_argument(
        "--manifest",
        default="Assets/_TideEcho/Art/character_composite_regeneration_manifest.json",
        help="Composite art regeneration manifest path.",
    )
    parser.add_argument(
        "--out",
        default="Assets/_TideEcho/Art/GeneratedConcepts/character_composite_art_jobs.jsonl",
        help="Output JSONL job list.",
    )
    args = parser.parse_args()

    manifest_path = Path(args.manifest)
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    contract = manifest["sprite_contract"]
    directions = contract["directions"]
    frame_count = contract["frame_count_per_direction"]
    jobs = []

    for character in manifest["characters"]:
        actions = sorted(set(character["lower_actions"] + character["upper_actions"] + full_body_aliases(character)))
        for action in actions:
            for direction in directions:
                for frame in range(1, frame_count + 1):
                    filename = f"{character['character_id']}_full_{action}_{direction}_{frame:02d}.png"
                    output_path = (
                        f"{manifest['output_root']}/{character['character_id']}/"
                        f"{action}/{direction}/{filename}"
                    )
                    jobs.append(
                        {
                            "character_id": character["character_id"],
                            "character_name_cn": character["character_name_cn"],
                            "style_reference": f"{manifest['style_reference_root']}/{character['style_reference']}",
                            "layer": "full",
                            "action": action,
                            "direction": direction,
                            "frame": frame,
                            "output_path": output_path,
                            "prompt": build_prompt(character, action, direction, frame),
                        }
                    )

    out_path = Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(
        "\n".join(json.dumps(job, ensure_ascii=False) for job in jobs) + "\n",
        encoding="utf-8",
    )
    print(f"Wrote {len(jobs)} jobs to {out_path}")


def full_body_aliases(character):
    if character["character_id"] == "echo_ruri":
        return ["idle", "walk", "run", "interact"]
    return []


def build_prompt(character, action, direction, frame):
    action_note = describe_action(action)
    return (
        "Create one production-ready transparent 2D anime RPG sprite frame. "
        f"Character: {character['character_name_cn']} ({character['character_id']}). "
        "Match the provided character expression sheet style: clean anime line art, soft cel shading, "
        "visual novel character design adapted to readable 128x128 gameplay sprites. "
        "Sprite content: full-body character, including head, torso, arms, legs, feet, clothing, and any held equipment. "
        f"Action: {action} ({action_note}). Direction: {direction}. Animation frame: {frame} of 4. "
        "Canvas: 128x128 px, transparent background, centered feet/base anchor, no shadow, no UI, no text, no watermark. "
        "Keep proportions consistent with all other frames for the same character. "
        "Do not crop hair, hands, clothing, or equipment. "
        "The whole character must fit inside the frame with the feet/base anchored consistently."
    )


def describe_action(action):
    descriptions = {
        "idle": "standing idle lower-body pose",
        "walk": "walking cycle lower-body pose",
        "run": "running cycle lower-body pose",
        "float_idle": "floating idle lower-body/ghost tail pose",
        "drift_move": "slow drifting movement lower-body/ghost tail pose",
        "phase_dash": "fast phasing movement lower-body/ghost tail pose",
        "neutral": "empty hands neutral upper-body pose",
        "interact": "reaching or touching interaction pose",
        "reach_interact": "ghostly reaching interaction pose",
        "flashlight": "holding or using a flashlight",
        "camera_aim": "holding an old camera and aiming",
        "camera_shot": "pressing shutter on old camera",
        "camera_flash": "camera flash reaction pose",
        "camera_shot_flash": "camera shutter with flash pose",
        "melee_attack": "swinging a crowbar or close-range tool",
        "relic_cast": "holding cracked shell relic and casting tide echo energy",
        "attack": "direct attack upper-body pose",
        "echo_attack": "ghostly echo attack pose",
        "echo_assist": "supporting echo-energy gesture",
        "guard": "defensive guard pose",
        "signal_command": "commanding or signaling gesture",
        "examine": "investigating or examining with focused hands",
        "heal_aid": "medical aid or healing gesture",
        "gesture": "formal speaking or ritual gesture",
        "ritual_bell": "using a ritual bell",
        "hurt": "damage reaction pose",
        "hurt_distort": "distorted ghost damage reaction pose",
        "dissolve": "ghost dissolving pose",
    }
    return descriptions.get(action, "character action pose")


if __name__ == "__main__":
    main()
