"""Convert a solid-green sprite sheet to straight-alpha RGBA without redrawing it."""

from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter


def remove_green(source: Path, destination: Path) -> tuple[int, int, int, int, int]:
    rgb = np.asarray(Image.open(source).convert("RGB"), dtype=np.float32)
    red, green, blue = np.moveaxis(rgb, -1, 0)

    # Retain cyan eyes and gold/purple art because their blue or red channel is
    # at least as strong as green. JPEG compression creates colored ringing, so
    # make a clean silhouette first and rebuild only a narrow antialiased edge.
    green_contribution = np.maximum(0.0, green - np.maximum(red, blue))
    subject = green_contribution < 72.0
    solid_mask = Image.fromarray((subject * 255).astype(np.uint8), "L").filter(
        ImageFilter.MedianFilter(3)
    )
    subject = np.asarray(solid_mask, dtype=np.uint8) >= 128
    alpha_image = solid_mask.filter(ImageFilter.GaussianBlur(0.65))
    alpha = np.asarray(alpha_image, dtype=np.float32)
    alpha[alpha < 7.0] = 0.0
    alpha[alpha > 248.0] = 255.0

    # Remove residual green from solid subject pixels, then extend those clean
    # colors a few pixels under the soft alpha edge to avoid a dark/green halo.
    foreground = rgb.copy()
    foreground[..., 1] = np.minimum(foreground[..., 1], np.maximum(foreground[..., 0], foreground[..., 2]))
    assigned = subject.copy()
    for _ in range(6):
        sums = np.zeros_like(foreground)
        counts = np.zeros(assigned.shape, dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)):
            shifted_mask = np.roll(np.roll(assigned, dy, axis=0), dx, axis=1)
            shifted_color = np.roll(np.roll(foreground, dy, axis=0), dx, axis=1)
            sums += shifted_color * shifted_mask[..., None]
            counts += shifted_mask
        newly_assigned = ~assigned & (counts > 0)
        if not np.any(newly_assigned):
            break
        foreground[newly_assigned] = sums[newly_assigned] / counts[newly_assigned, None]
        assigned[newly_assigned] = True
    foreground = np.clip(foreground, 0.0, 255.0)
    foreground[alpha == 0.0] = 0.0

    rgba = np.dstack((foreground, alpha)).astype(np.uint8)
    destination.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(rgba, "RGBA").save(destination, optimize=True)

    transparent = int(np.count_nonzero(rgba[..., 3] == 0))
    opaque = int(np.count_nonzero(rgba[..., 3] == 255))
    partial = int(rgba.shape[0] * rgba.shape[1] - transparent - opaque)
    return rgba.shape[1], rgba.shape[0], transparent, opaque, partial


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    width, height, transparent, opaque, partial = remove_green(args.source, args.destination)
    print(
        f"{args.destination}: {width}x{height} RGBA; "
        f"transparent={transparent}, opaque={opaque}, edge={partial}"
    )


if __name__ == "__main__":
    main()
