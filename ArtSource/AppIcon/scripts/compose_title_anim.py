"""python3 compose_title_anim.py PLAYER.png HALL.png TITLE_FRAMES_DIR : the moving title, review/title_animation.gif and .mp4"""
import sys, os, glob, math, subprocess, tempfile
from PIL import Image, ImageDraw, ImageFilter
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); L = Image.LANCZOS; N = 1024
fg = Image.open(sys.argv[1]).convert('RGBA').resize((N, N), L); bg = Image.open(sys.argv[2]).convert('RGBA').resize((N, N), L)
m = Image.new('L', (108, 108)); ImageDraw.Draw(m).ellipse((12, 8, 96, 50), fill=205)
bg.alpha_composite(Image.merge('RGBA', [Image.new('L', (N, N), v) for v in (6, 16, 58)] + [m.filter(ImageFilter.GaussianBlur(9)).resize((N, N), Image.BICUBIC)]))
sh = Image.new('RGBA', (N, N)); sh.paste((4, 10, 36, 255), (0, 0), fg.getchannel('A').filter(ImageFilter.GaussianBlur(N / 45)).point(lambda v: int(v * .6))); sh.alpha_composite(fg)
F = sorted(glob.glob(sys.argv[3] + '/t_*.png')); T = tempfile.mkdtemp(); c = round(N * .62); x = (N - c) // 2; y = x - 5; small = []
for i, f in enumerate(F):
    o = bg.copy(); t = Image.open(f).convert('RGBA').resize((N, N), L); s = Image.new('RGBA', (N, N)); s.paste((4, 10, 36, 255), (0, 8), t.getchannel('A').filter(ImageFilter.GaussianBlur(9)).point(lambda v: int(v * .7)))
    o.alpha_composite(s); o.alpha_composite(t); p = Image.new('RGBA', (N, N)); p.paste(sh, (0, round(3 + 3 * math.sin(2 * math.pi * i / len(F))))); o.alpha_composite(p)
    o = o.convert('RGB').crop((x, y, x + c, y + c)); o.resize((720, 720), L).save(f'{T}/{i:03d}.png'); small.append(o.resize((400, 400), L))
subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', '24', '-i', f'{T}/%03d.png', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '18', f'{root}/review/title_animation.mp4'], check=True)
subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', '24', '-i', f'{T}/%03d.png', '-vf', 'fps=20,scale=400:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4', f'{root}/review/title_animation.gif'], check=True)
s = Image.new('RGB', (1600, 800))
for k, i in enumerate((8, 16, 20, 24, 30, 40, 52, 69)): s.paste(small[i], (400 * (k % 4), 400 * (k // 4)))
s.save(sys.argv[3] + '/strip.png')
