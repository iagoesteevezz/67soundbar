# /// script
# requires-python = "==3.12.*"
# dependencies = ["imageio-ffmpeg", "numpy", "scipy", "opencv-python-headless", "pymatting", "torch", "ultralytics"]
# ///
"""Genera assets/67.wav y assets/sprites/*.png a partir de assets/67video.mp4.

    uv run tools/make-sprites.py [carpeta_de_trabajo]

En la carpeta de trabajo se guardan los fotogramas y las mascaras de SAM 2 (varios
minutos en CPU), de modo que repetir el resto del proceso es rapido.
"""
import os, subprocess, sys, tempfile
from multiprocessing import Pool

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")  # one process per frame is already parallel
from pathlib import Path

import cv2
import numpy as np
from scipy.ndimage import binary_fill_holes, gaussian_filter, gaussian_filter1d

ROOT = Path(__file__).resolve().parent.parent
VIDEO = ROOT / "assets/67video.mp4"
OUT = ROOT / "assets/sprites"

N = 1080                  # the picture is a centred square in a 16:9 video
KID = range(0, 44)        # the monster covers him from 44 on
MONSTER = range(54, 109)  # 47-53 are the white flash
PAD = 100                 # room around the square for the shadow and for hair cut by the frame
SIZE = 448                # side of the exported sprites
BAR = 1000                # row of the square that sits on the top edge of the volume bar


def load(i, work):
    return cv2.imread(str(work / f"{i:03}.png"))[:, 420:420 + N]


def segment(work):
    """Masks for (kid, gesturing arm), tracked with SAM 2 from a few clicks on frame 0."""
    from ultralytics.models.sam import SAM2VideoPredictor

    clip = work / "kid.avi"
    writer = cv2.VideoWriter(str(clip), cv2.VideoWriter_fourcc(*"MJPG"), 30, (N, N))
    for i in KID:
        im = load(i, work).astype(np.float32)
        if i > 33:  # undo the fade to black so the tracker keeps seeing him
            im *= min(8, 235 / max(20, np.percentile(im[:400], 97)))
        writer.write(np.clip(im, 0, 255).astype(np.uint8))
    writer.release()

    os.chdir(work)  # the weights are downloaded to the current folder
    predictor = SAM2VideoPredictor(overrides=dict(
        conf=.1, task="segment", mode="predict", imgsz=1024, model="sam2.1_s.pt", save=False, verbose=False))
    points = [[[648, 456], [600, 790], [480, 760], [560, 330], [984, 480], [330, 480]],
              [[816, 744], [1010, 740], [760, 650], [600, 600], [984, 480], [648, 456]]]
    labels = [[1, 1, 1, 1, 0, 0], [1, 1, 1, 0, 0, 0]]
    masks = np.zeros((len(KID), 2, N, N), np.uint8)
    for i, r in enumerate(predictor(source=str(clip), points=points, labels=labels, stream=True)):
        masks[i] = r.masks.data.cpu().numpy()
    return masks


def ellipse(size):
    return cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (size, size))


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def export(name, rgb, alpha, shadow=0, shift=(0, 0)):
    """rgb in 0..1, alpha 0..1, both N x N or padded; adds a soft black shadow and saves."""
    size = N + 2 * PAD
    move = np.float32([[1, 0, PAD + shift[0]], [0, 1, PAD + shift[1]]])
    if rgb.shape[0] == N:
        rgb = cv2.warpAffine(rgb.astype(np.float32), move, (size, size), borderMode=cv2.BORDER_REPLICATE)
        alpha = cv2.warpAffine(alpha.astype(np.float32), move, (size, size))
    out = alpha + np.clip(gaussian_filter(alpha, 9) * 1.6, 0, 1) * shadow * (1 - alpha)
    premultiplied = rgb * alpha[..., None]
    small = cv2.resize(np.dstack([premultiplied, out]).astype(np.float32), (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    a = small[..., 3:]
    straight = np.where(a > 1 / 255, small[..., :3] / np.maximum(a, 1e-4), 0)
    image = np.clip(np.dstack([straight, a]) * 255 + .5, 0, 255).astype(np.uint8)
    cv2.imwrite(str(OUT / f"{name}.png"), image, [cv2.IMWRITE_PNG_COMPRESSION, 9])


def matte(i, work, mask):
    """Soft edges and clean edge colours; solved only in a band around the mask, at half resolution."""
    cache = work / f"matte{i:03}.npz"
    if not cache.exists():
        from pymatting import estimate_alpha_cf, estimate_foreground_ml

        half = N // 2
        small = cv2.resize(load(i, work).astype(np.float64) / 255, (half, half), interpolation=cv2.INTER_AREA)
        m = cv2.resize(mask, (half, half), interpolation=cv2.INTER_AREA)
        trimap = np.full((half, half), .5)
        trimap[cv2.erode(m, ellipse(13), borderValue=1) > 0] = 1
        trimap[cv2.dilate(m, ellipse(9)) == 0] = 0
        alpha = estimate_alpha_cf(small, trimap)
        np.savez(cache, alpha=alpha, rgb=estimate_foreground_ml(small, alpha))
    data = np.load(cache)
    return cv2.resize(data["rgb"], (N, N)), cv2.resize(data["alpha"], (N, N))


def kid(job):
    i, work, masks, shift_x, shift_y, gain = job
    body, arm = masks[0] > 0, masks[1] > 0
    mask = binary_fill_holes(cv2.morphologyEx((body | arm).astype(np.uint8), cv2.MORPH_CLOSE, ellipse(21)))
    count, labels, stats, _ = cv2.connectedComponentsWithStats(mask.astype(np.uint8))
    mask = (labels == 1 + np.argmax(stats[1:, cv2.CC_STAT_AREA])).astype(np.uint8)

    rgb, alpha = matte(i, work, mask)
    alpha = smooth(.25, .8, gaussian_filter(alpha, 3.5))  # also irons out the jagged tracker edges

    # The arm belongs to somebody who is not in the sprite: let it fade out past the body.
    right = np.percentile(np.nonzero(body)[1], 99.5)
    alpha = alpha * (1 - smooth(right + 30, right + 170, np.arange(N, dtype=np.float64)))[None, :]

    # Where the picture cuts the left shoulder, round it instead of leaving a straight edge.
    y, x = np.mgrid[0:N, 0:N].astype(np.float64)
    if body[-200:, 2].any():
        inner = 190
        outside = np.flatnonzero(~body[:-60, inner])
        top = outside[-1] if len(outside) else 0
        rise = np.clip((N - y) / (N - top), 0, 1)
        inset = inner * (1 - np.sqrt(1 - rise ** 2))
        alpha = alpha * np.where(y >= top, smooth(0, 10, x - inset), 1)

    rgb = np.clip(rgb * gain, 0, 1)
    export(f"kid{i:02}", rgb, np.clip(alpha, 0, 1), .45, (shift_x, shift_y))


def monster(job):
    """The monsters are light on black, and the app draws a black wave behind them: keep only the light."""
    i, work = job
    im = load(i, work).astype(np.float64) / 255
    floor = np.median(im.reshape(-1, 3), axis=0) + .06 if i < 67 else .012  # fading flash / grey background
    im = np.clip((im - floor) / (1 - floor), 0, 1)
    if i >= 86: im = np.clip(im * 1.5, 0, 1) ** .85  # the last ones are very dim

    # Fade into the black whatever runs out of the picture; the cropped hair, more slowly.
    along = np.arange(N, dtype=np.float64)
    edge = smooth(0, 90, np.minimum(along, N - 1 - along))
    top = smooth(0, 150, along)
    im = im * (edge[None, :] * np.where(along < N / 2, top, 1)[:, None])[..., None]

    light = im.max(axis=2)
    export(f"monster{i - MONSTER[0]:02}", im / np.maximum(light, 1e-3)[..., None], light)


def main():
    work = Path(sys.argv[1] if len(sys.argv) > 1 else Path(tempfile.gettempdir()) / "67sprites").resolve()
    work.mkdir(parents=True, exist_ok=True)
    OUT.mkdir(parents=True, exist_ok=True)
    import imageio_ffmpeg
    ffmpeg = [imageio_ffmpeg.get_ffmpeg_exe(), "-v", "error", "-y", "-i", str(VIDEO)]
    subprocess.run(ffmpeg + ["-vn", "-c:a", "pcm_s16le", str(ROOT / "assets/67.wav")], check=True)
    subprocess.run(ffmpeg + ["-start_number", "0", str(work / "%03d.png")], check=True)

    cache = work / "masks.npy"
    if not cache.exists(): np.save(cache, segment(work))
    masks = np.load(cache)

    # Keep the head centred, and the picture above the monster's hair that peeks in at the end.
    centres = []
    for i in KID:
        rows = np.flatnonzero(masks[i, 0].any(axis=1))
        centres.append(np.flatnonzero(masks[i, 0][rows[0]:rows[0] + 260].any(axis=0))[[0, -1]].mean())
    centres = gaussian_filter1d(centres, 2.5)
    frames = np.array(KID)
    shift_y = 110 * smooth(26, 33, frames)

    # The video fades to black; hold the light longer and end as a dark silhouette at the drop.
    level = np.array([np.percentile(load(i, work)[:300].max(axis=2), 95) / 255 for i in KID])
    wanted = 1 - .8 * smooth(37, 44, frames)
    gain = np.where(frames >= 33, np.minimum(wanted / np.maximum(level, .02), 6), 1)

    for old in OUT.glob("*.png"): old.unlink()
    with Pool(max(1, (os.cpu_count() or 2) // 2)) as pool:
        a = pool.map_async(kid, [(i, work, masks[i], N / 2 - centres[i], shift_y[i], gain[i]) for i in KID], chunksize=1)
        b = pool.map_async(monster, [(i, work) for i in MONSTER], chunksize=1)
        a.get(); b.get()
    files = list(OUT.glob("*.png"))
    print(f"OK: {len(files)} sprites, {sum(f.stat().st_size for f in files) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
