#!/usr/bin/env python3
"""AUD-005 original CC0 synthesis, PCM checks and visual review. No source audio is sampled."""
from dataclasses import dataclass
from functools import partial
from pathlib import Path
import hashlib
import json
import os
import re
import subprocess
import sys
import tempfile

import numpy as np
from scipy import signal

sys.dont_write_bytecode = True
from audio_common import SR, envelope, insert, modes, noise, read, times, write
from build_construction_sounds import gain, publish, seam_checks, smoothstep
from build_repair_sounds import db, format_matches, peak

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT/"export"
REVIEW = ROOT/"review/AUD-005"
SEED = 418005
KNOCKS = [f"tool_knock_{i:02}" for i in range(1,5)]
HALL = "amb_hall_loop"
TRUE_PEAK_CEILING = -1.15


@dataclass(frozen=True)
class Sound:
    group: str
    seconds: float
    bounds: tuple
    delta_lu: float
    synth: object
    loop: bool = False
    variant_lu: float = 0


def phase(hz):
    return 2*np.pi*np.cumsum(hz)/SR


def gate(t, start, attack, end, release):
    return smoothstep((t-start)/attack)*smoothstep((end-t)/release)


def wrap(dst, x, at, level=1):
    indices = (round(at*SR)+np.arange(len(x))) % len(dst)
    dst[indices] += level*x


def periodic_angle(t, cycles):
    return 2*np.pi*cycles*t/(len(t)/SR)


def bike(rng, t):
    turn = periodic_angle(t,4)
    motor_phase = periodic_angle(t,197)+.17*np.sin(turn+.2)+.052*np.sin(2*turn+1.1)
    fan = .62*noise(rng,len(t),150,1440)+.21*noise(rng,len(t),600,2650)
    air = (.83+.09*np.cos(turn+.9)+.048*np.cos(2*turn-.35))*fan
    whirr = (.17*np.sin(motor_phase)+.12*np.sin(2*motor_phase+.4)+
             .066*np.sin(4*motor_phase-.6)+.035*np.sin(7*motor_phase))
    bearing = noise(rng,len(t),96,370)*(.12+.039*np.sin(2*turn+1.8))
    return air+whirr+bearing


def treadmill(rng, t):
    rotor = periodic_angle(t,297)+.19*np.sin(periodic_angle(t,6))+.052*np.sin(periodic_angle(t,13))
    belt = noise(rng,len(t),220,2500)
    seam_ripple = .85+.04*np.sin(periodic_angle(t,5))+.035*np.sin(periodic_angle(t,9)+2)
    return (.44*np.sin(rotor)+.30*np.sin(2*rotor+.68)+.17*np.sin(3*rotor+1.5)
            +.085*np.sin(6*rotor+.51)+.036*np.sin(8*rotor)
            +.47*seam_ripple*belt+.16*noise(rng,len(t),80,420)
            +.067*noise(rng,len(t),1280,3930))


def row(rng, t, load):
    d = len(t)/SR
    draw = .40*d
    fan = smoothstep(t/(draw*.75))*np.exp(-np.maximum(t-draw,0)/(.23*d))
    fan *= smoothstep((d-t)/(.25*d))
    pitch = phase(44+104*fan)
    out = fan*(.53*noise(rng,len(t),140,1500)+.18*noise(rng,len(t),700,2700)
               +.105*np.sin(pitch)+.075*np.sin(3*pitch+.2))
    tap_t = times(.039)
    for begin, duration, level in ((.002,draw,1),(.48*d,.47*d,.54)):
        at = begin
        while at < begin+duration:
            p = (at-begin)/duration
            speed = .32+.68*np.sin(np.pi*p)**.68
            tooth = modes(tap_t, np.asarray([452,1190,2340,4680])*rng.uniform(.83,1.17),
                          [.011,.0046,.0023,.0013],[.41,.63,.36,.15])
            tooth += .52*noise(rng,len(tap_t),540,4530)*envelope(tap_t,.0033,.00029)
            insert(out,tooth,at,level*(.43+.64*speed)*rng.uniform(.52,1.24))
            at += rng.uniform(.86,1.19)/((13+24*speed)*load)
    bumper = modes(tap_t,[138,320,630],[.022,.010,.005],[.75,.34,.15])
    insert(out,bumper,.001,.63)
    insert(out,bumper,.94*d,.28)
    return out


def weight(rng, t, mass, pitch, rebounds):
    x = modes(t,np.array([78,133,204,413,835])*pitch,
              np.array([.040,.033,.020,.013,.008])*mass,[.73,.72,.48,.21,.10])
    x += .56*noise(rng,len(t),64,890)*envelope(t,.012,.0013)
    x += modes(t,np.array([1210,1840,2880,4360])*pitch,
               [.031,.025,.013,.006],[.35,.17,.13,.05])
    x += .32*noise(rng,len(t),1080,4720)*envelope(t,.0049,.00025)
    for j, at in enumerate(rebounds):
        t2 = times(.16)
        response = modes(t2,np.array([137,326,617,1430,2210])*pitch*rng.uniform(.91,1.12),
                         [.040,.024,.020,.016,.009],[.81,.32,.16,.13,.07])
        response += .48*noise(rng,len(t2),150,1700)*envelope(t2,.009,.0009)
        insert(x,response,at,(.44 if j==0 else .22 if j==1 else .13))
    return x


def cup(rng, t, pitch, saucer, at):
    x = modes(t,np.array([670,1070,1780,2760,4650])*pitch,
              [.025,.042,.024,.015,.0065],[.32,.68,.38,.28,.09])
    x += modes(t,[178,320,570],[.028,.015,.007],[.23,.20,.10])*(1.15-.72*saucer)
    x += .65*noise(rng,len(t),480,6060)*envelope(t,.0035,.00025)
    t2 = times(.13)
    for j, when in enumerate(at):
        touch = modes(t2,np.array([1110,1740,2870,3910])*pitch*(1.02+.025*j),
                      [.018,.017,.013,.008],[.60,.26,.27,.12])
        touch += .46*noise(rng,len(t2),470,5340)*envelope(t2,.0027,.00045)
        insert(x,touch,when,(.52 if j==0 else .23)*(.56+.44*saucer))
    return x


def coffee(rng,t):
    d = len(t)/SR
    drive = gate(t,.012,.133,1.970,.242)
    load = .89+.038*np.sin(2*np.pi*14.5*t)+.050*np.sin(2*np.pi*5.2*t+.44)
    spindle = phase((52+126*drive)*load)
    grain = noise(rng,len(t),610,5640)
    burrs = noise(rng,len(t),260,2200)
    grinding = drive*(.38*np.sin(spindle)+.26*np.sin(2*spindle+.2)
                      +.175*np.sin(4*spindle+.7)+.09*np.sin(8*spindle+.8)
                      +(.36+.24*np.sin(2*np.pi*23*t)**2)*burrs+.24*grain)
    steam = gate(t,1.986,.118,d-.025,.39)
    tremor = noise(rng,len(t),6,44)
    spray = (noise(rng,len(t),660,5950)*(.68+.15*tremor)
             +.22*noise(rng,len(t),210,1690)+.15*noise(rng,len(t),3150,8600))
    x = grinding+steam*spray
    click = times(.043)
    strike = modes(click,[480,1030,2100],[.008,.006,.003],[.46,.31,.16])
    strike += .58*noise(rng,len(click),710,3650)*envelope(click,.0034,.00032)
    insert(x,strike,0,.71)
    insert(x,strike,1.976,.49)
    for at in (2.12,2.21,2.35,2.49,2.64,3.54,3.69,3.87):
        t2 = times(.119)
        puff = noise(rng,len(t2),990,5340)*envelope(t2,.022,.005)
        insert(x,puff,at,rng.uniform(.16,.36))
    return x


def shower(rng,t):
    low = noise(rng,len(t),185,750)
    splash = noise(rng,len(t),730,3200)
    spray = noise(rng,len(t),1870,8250)
    ripple = .96+.04*np.sin(periodic_angle(t,3))+.028*np.cos(periodic_angle(t,7)+.88)
    x = .15*low+(.48+.033*np.cos(periodic_angle(t,4)+.47))*splash+.34*ripple*spray
    for _ in range(round(210*len(t)/SR)):
        droplet = times(rng.uniform(.009,.029))
        bright = rng.uniform(.72,1.48)
        tile = modes(droplet,np.array([820,1690,3140])*bright,
                     [.006,.0033,.0025],[.32,.38,.23])
        tile += .70*noise(rng,len(droplet),970*bright,4100*bright)*envelope(droplet,.0041,.00031)
        wrap(x,tile,rng.uniform(0,len(t)/SR),rng.uniform(.066,.25))
    return x


def vending(rng,t):
    button = times(.072)
    press = modes(button,[492,1150,1722],[.010,.007,.004],[.37,.54,.24])
    press += .58*noise(rng,len(button),430,3750)*envelope(button,.0036,.00039)
    drive = gate(t,.095,.102,.755,.137)
    rotation = phase((65+60*drive)*(1+.018*np.sin(2*np.pi*19*t)))
    gearbox = (.38*np.sin(rotation)+.30*np.sin(3*rotation+.5)+.19*np.sin(6*rotation)
               +.12*noise(rng,len(t),390,3300))
    x = .49*drive*gearbox
    insert(x,press,0)
    insert(x,press,.743,.34)
    for at, level, pitch in ((.782,.43,1.16),(.883,1.07,.89),(1.044,.72,.84),(1.168,.41,1.08),(1.272,.22,.93)):
        b = times(.146)
        bottle = modes(b,np.array([112,206,498,1182,2410])*pitch,
                       [.044,.025,.017,.012,.006],[.83,.57,.23,.19,.09])
        bottle += .68*noise(rng,len(b),160,3000)*envelope(b,.009,.0011)
        bottle += .18*noise(rng,len(b),120,840)*envelope(b,.044,.010)
        insert(x,bottle,at,level)
    slide = times(.178)
    drag = noise(rng,len(slide),480,1980)*gate(slide,0,.016,.172,.074)
    insert(x,drag,1.245,.23)
    return x


# Oral resonances for open, rounded and front voiced sounds. No text or recordings.
FORMANTS = np.array([
    [710,1180,2540], [512,880,2470], [346,1040,2180], [440,1960,2555],
    [610,1510,2520], [307,2150,2900], [551,1360,2340], [390,800,2300],
])


def voiced(rng, seconds, register, vowel, vowel_end, lift, energy, shout=False):
    t = times(seconds)
    u = t/seconds
    vibrato = np.sin(2*np.pi*(4.3+rng.uniform(-1,1))*t+rng.uniform(0,6))
    tune = 1+lift*(np.sin(np.pi*u*.94)-.15*u)+.014*vibrato-.18*u**3
    if shout:
        tune += .19*np.sin(np.pi*np.minimum(1,1.48*u))
    f0 = register*tune
    glottal = phase(f0)
    ratio = smoothstep((u-.17)/.64)
    centres = FORMANTS[vowel,None,:]*(1-ratio[:,None])+FORMANTS[vowel_end,None,:]*ratio[:,None]
    centres *= rng.uniform(.88,1.15)
    widths = (103,171,230) if shout else (123,178,252)
    strengths = (1.17,.57,.30) if shout else (1.04,.58,.21)
    out = np.zeros(len(t))
    count = 25 if shout else 21
    for k in range(1,count+1):
        harmonic = k*f0
        resonance = .125*np.exp(-(harmonic/1300)**1.5)
        for centre, width, level in zip(centres.T,widths,strengths):
            resonance += level*np.exp(-.5*((harmonic-centre)/width)**2)
        out += resonance * np.sin(k*glottal+rng.uniform(-.28,.28)) / k**(.72 if shout else .94)
    breath = noise(rng,len(t),600 if shout else 300,5300 if shout else 3900)
    attack = min(.052 if shout else .022,seconds*.20)
    end = seconds*(.44 if shout else .35)
    emphatic_tail = (1-.57*u)*(.88+.12*np.sin(np.pi*u*1.35)**2)
    vowel_shape = gate(t,0,attack,seconds,end)*emphatic_tail
    breath_shape = gate(t,0,.010,seconds,min(.064,seconds*.45))*(.60+.56*u)
    return energy*(out*vowel_shape+(.074 if shout else .046)*breath*breath_shape)


def murmur(rng,t):
    d = len(t)/SR
    x = .026*noise(rng,len(t),170,1500)+.010*noise(rng,len(t),800,3600)
    for voice in range(32):
        register = (rng.uniform(103,172) if voice<17 else rng.uniform(177,263))
        level = rng.uniform(.33,.75)
        at = rng.uniform(0,.82)
        while at < d:
            n = int(rng.integers(2,6))
            vowel = int(rng.integers(8))
            for _ in range(n):
                length = rng.uniform(.104,.249)
                end = int(rng.integers(8))
                v = voiced(rng,length,register*rng.uniform(.91,1.10),vowel,end,
                           rng.uniform(-.12,.13),level*rng.uniform(.47,1.0))
                wrap(x,v,at)
                at += length*rng.uniform(.71,1.21)
                vowel = end
            at += rng.uniform(.105,1.27)
    return x


def handclap(rng,duration,tone,wide):
    t = times(duration)
    body = noise(rng,len(t),250*tone,1790*tone)
    outer = noise(rng,len(t),784*tone,5260*tone)
    sharp = noise(rng,len(t),1280*tone,7000*tone)
    x = 1.09*outer*envelope(t,.0048*wide,.00036)
    x += .84*body*envelope(t,.0093*wide,.0011)
    x += .22*sharp*envelope(t,.0013,.00019)
    x += modes(t,np.array([539,963,1580])*tone,[.0065,.0055,.0039],[.16,.19,.11])
    # Some hands hit at heel and fingertips a few milliseconds apart.
    rebound = noise(rng,len(t),670*tone,3310*tone)*envelope(t,.0046,.0004)
    insert(x,rebound,rng.uniform(.0028,.0068),rng.uniform(.25,.55))
    return x


def applause(rng,t,people,pace):
    duration = len(t)/SR
    x = np.zeros(len(t))
    for person in range(people):
        at = 0 if person==0 else rng.uniform(.033,.56 if pace<4.2 else .41)
        end = duration-rng.uniform(.10,.99)
        interval = 1/(pace*rng.uniform(.72,1.21))
        loud = rng.uniform(.32,.85)
        pitch = rng.uniform(.71,1.30)
        while at < end:
            decay = .94-.74*smoothstep((at/duration-.39)/.59)
            clap = handclap(rng,.061,pitch*rng.uniform(.88,1.12),rng.uniform(.85,1.25))
            insert(x,clap,at,decay*loud*rng.uniform(.64,1.28))
            at += interval*rng.uniform(.83,1.20)
    # A couple of weak claps trail the group so the fade has a natural release.
    for time in (duration-.189,duration-.107):
        insert(x,handclap(rng,.065,1.02,1.10),time,rng.uniform(.096,.14))
    return x


def cheer(rng,t,people,high):
    d = len(t)/SR
    puff = .52*noise(rng,len(t),410,2500)*gate(t,0,.044,d-.028,.44)
    x = puff
    for person in range(people):
        at = rng.uniform(.015,.39) if person else 0
        length = rng.uniform(.47,1.13) * (d/2.1)**.46
        reg = rng.uniform(147,260)*high if person%3 else rng.uniform(205,387)*high
        first = int(rng.choice([0,1,2,4,7]))
        second = int(rng.choice([0,1,3,7]))
        v = voiced(rng,length,reg,first,second,rng.uniform(.04,.31),rng.uniform(.52,1.15),shout=True)
        insert(x,v,at)
        if person%3==0:
            when = at+length*rng.uniform(.49,.93)
            tail = min(d-.10-when,rng.uniform(.31,.77))
            if tail>.1:
                insert(x,voiced(rng,tail,reg*.87,second,7,.11,rng.uniform(.19,.46),shout=True),when)
    for at in sorted(rng.uniform(.10,d-.115,size=people//2+2)):
        clap = handclap(rng,.061,rng.uniform(.80,1.20),1.02)
        insert(x,clap,at,.31*gate(np.array([at]),0,.18,d-.046,.52)[0])
    x *= gate(t,0,.014,d-.010,.25)
    return x


SOUNDS = {
    "gym_bike_loop": Sound("gym_bike",5.20,(4,6),-10,bike,True),
    "gym_treadmill_loop": Sound("gym_treadmill",5.40,(4,6),-10,treadmill,True),
    "gym_row_01": Sound("gym_row",1.56,(1,2),-6,partial(row,load=1.03),variant_lu=-.19),
    "gym_row_02": Sound("gym_row",1.83,(1,2),-6,partial(row,load=.86),variant_lu=.19),
    "gym_weight_01": Sound("gym_weight",.393,(.3,.8),-3,partial(weight,mass=1.0,pitch=.98,rebounds=(.079,.176)),variant_lu=.16),
    "gym_weight_02": Sound("gym_weight",.481,(.3,.8),-3,partial(weight,mass=1.34,pitch=.77,rebounds=(.105,.223,.326)),variant_lu=-.19),
    "gym_weight_03": Sound("gym_weight",.365,(.3,.8),-3,partial(weight,mass=.83,pitch=1.23,rebounds=(.067,.151,.239)),variant_lu=.03),
    "cafe_cup_01": Sound("cafe_cup",.288,(.2,.6),-5,partial(cup,pitch=1.07,saucer=.93,at=(.052,.137)),variant_lu=-.22),
    "cafe_cup_02": Sound("cafe_cup",.348,(.2,.6),-5,partial(cup,pitch=.79,saucer=.21,at=(.082,.182)),variant_lu=.08),
    "cafe_cup_03": Sound("cafe_cup",.267,(.2,.6),-5,partial(cup,pitch=1.28,saucer=.78,at=(.043,.121)),variant_lu=.14),
    "cafe_coffee_machine": Sound("cafe_coffee_machine",4.18,(3,5),-6,coffee),
    "shower_loop": Sound("shower",6.4,(5,8),-10,shower,True),
    "vending_drop": Sound("vending",1.52,(1,2),-3,vending),
    "crowd_murmur_loop": Sound("crowd_murmur",10.4,(8,12),-10,murmur,True),
    "crowd_applause_01": Sound("crowd_applause",2.57,(2,4),-3,partial(applause,people=16,pace=4.2),variant_lu=-.26),
    "crowd_applause_02": Sound("crowd_applause",3.17,(2,4),-3,partial(applause,people=23,pace=3.7),variant_lu=.23),
    "crowd_applause_03": Sound("crowd_applause",3.74,(2,4),-3,partial(applause,people=20,pace=4.5),variant_lu=.03),
    "crowd_cheer_01": Sound("crowd_cheer",1.96,(1.5,3),-2,partial(cheer,people=15,high=1.00),variant_lu=-.16),
    "crowd_cheer_02": Sound("crowd_cheer",2.47,(1.5,3),-2,partial(cheer,people=21,high=.89),variant_lu=.16),
}


def measurement(path, pad=False):
    filters = "apad=whole_len=19200," if pad else ""
    command = ["/usr/bin/ffmpeg","-hide_banner","-nostdin","-threads","1","-filter_threads","1",
               "-i",str(path),"-af",filters+"ebur128=peak=true","-f","null","-"]
    log = subprocess.run(command,capture_output=True,text=True,check=True).stderr
    loudness = re.findall(r"I:\s+(-?[\d.]+) LUFS",log)
    true_peak = re.findall(r"Peak:\s+(-?[\d.]+) dBFS",log)
    if not loudness or not true_peak:
        raise RuntimeError(log)
    return float(loudness[-1]),float(true_peak[-1])


def choose_seam(x):
    """Select an ordinary low-discontinuity boundary in wrapped synthesis."""
    # RMS on either side is required to remain steady over a 250 ms listening window.
    hop = SR//4
    indices = np.arange(len(x))
    i = indices[(indices>=hop)&(indices<len(x)-hop)]
    powers = np.concatenate(([0],np.cumsum(x*x)))
    before = powers[i]-powers[i-hop]
    after = powers[i+hop]-powers[i]
    rms_delta = 10*np.log10(after/before)
    join = x[i]-x[i-1]
    slope = np.maximum(abs(x[i+1]-x[i]-join),abs(join-x[i-1]+x[i-2]))
    choose = i[np.argmin((abs(join)+.24*slope)*(1+4*abs(rms_delta))+0.006*abs(rms_delta))]
    return np.roll(x,-int(choose)),int(choose)


def prepare(raw,spec):
    x = raw-np.mean(raw)
    if spec.loop:
        return choose_seam(x)
    t = times(spec.seconds)
    x *= gate(t,0,.00048,spec.seconds,max(.028,min(.070,spec.seconds*.11)))
    return x,None


def loop_report(x, index):
    info = seam_checks(x)
    v = SR//4
    pre = np.sqrt(np.mean(x[-v:]**2))
    post = np.sqrt(np.mean(x[:v]**2))
    jump_db = db(post/pre)
    neighbours = np.array([np.sqrt(np.mean(x[i:i+v]**2)) for i in range(0,len(x)-v,v)])
    info.update(origin_frame=index,seam_rms_delta_db=round(jump_db,3),
                quarter_second_rms_range_db=round(db(neighbours.max()/neighbours.min()),3))
    info["passed"] = bool(info["passed"] and abs(jump_db)<=1)
    return info


def shot_report(x):
    edge = np.max(np.abs(x))*10**(-45/20)
    active = np.flatnonzero(abs(x)>edge)
    tail = (len(x)-1-active[-1])/SR
    return dict(attack_delay_ms_at_minus45db=round(float(active[0]/SR*1000),3),
                tail_below_minus45db_ms=round(float(tail*1000),3),
                last_3ms_pcm_peak_lsb=int(round(max(abs(x[-round(.003*SR):]))*32768)))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def build(work):
    refs = {name:dict(zip(("comparable_lufs","true_peak_dbtp"),measurement(EXPORT/f"{name}.wav",pad=True)))
            for name in (*KNOCKS,HALL)}
    knock = float(np.mean([refs[n]["comparable_lufs"] for n in KNOCKS]))
    failures = []
    result = {}
    buffers = {}
    notes = []
    for index,(name,spec) in enumerate(SOUNDS.items()):
        rng = np.random.default_rng(SEED+index*607)
        t = times(spec.seconds)
        x, origin = prepare(spec.synth(rng,t),spec)
        x *= gain(-8)/np.max(np.abs(x))
        probe = work/"level_probe.wav"
        write(probe,x)
        loudness,tp = measurement(probe,pad=True)
        target = knock+spec.delta_lu+spec.variant_lu
        target_gain = target-loudness
        amount = min(target_gain,TRUE_PEAK_CEILING-tp)
        path = work/f"{name}.wav"
        dither = None if spec.loop else np.random.default_rng(SEED+index*607+1)
        write(path,x*gain(amount),rng=dither)
        decoded,params = read(path)
        level, true_peak = measurement(path)
        comparable = measurement(path,pad=True)[0] if spec.seconds<.4 else level
        buffers[name] = decoded
        entry = dict(bytes=path.stat().st_size, sha256=digest(path),
                     channels=params.nchannels, sample_rate=params.framerate, bits=params.sampwidth*8,
                     pcm_format=params.comptype, duration_s=params.nframes/params.framerate, frames=params.nframes,
                     loop=spec.loop,integrated_lufs=level,comparable_lufs=comparable,
                     delta_lu_vs_knock=round(comparable-knock,3),target_comparable_lufs=round(target,3),
                     target_delta_lu_vs_knock=spec.delta_lu,true_peak_dbtp=true_peak,
                     peak_dbfs=round(peak(decoded),3), clipped_samples=int(np.count_nonzero(abs(decoded)>=32767/32768)),
                     peak_limited_level_reduction_db=round(max(0,target_gain-amount),3))
        if not format_matches(params) or not spec.bounds[0]<=entry["duration_s"]<=spec.bounds[1] or true_peak>-1 or entry["clipped_samples"]:
            failures.append(f"{name}: format, duration or peak ceiling")
        if abs(comparable-target)>.45:
            if target_gain>amount and comparable<target:
                notes.append(f"{name}: {target-comparable:.2f} LU below level target to preserve true-peak headroom.")
            else:
                failures.append(f"{name}: loudness target")
        if spec.loop:
            entry["loop_seam"] = loop_report(decoded,origin)
            if not entry["loop_seam"]["passed"]:
                failures.append(f"{name}: loop seam")
        else:
            entry["loop_seam"] = None
            entry.update(shot_report(decoded))
            if entry["attack_delay_ms_at_minus45db"]>10 or entry["last_3ms_pcm_peak_lsb"]>2 or entry["tail_below_minus45db_ms"]>125:
                failures.append(f"{name}: onset, silent end, or long tail")
        result[name] = entry
    groups = {}
    for group in dict.fromkeys(s.group for s in SOUNDS.values()):
        rows = [result[n] for n,s in SOUNDS.items() if s.group==group]
        levels = [v["comparable_lufs"] for v in rows]
        peaks = [v["true_peak_dbtp"] for v in rows]
        spread = max(levels)-min(levels)
        if spread>1.0 or len({v["sha256"] for v in rows})!=len(rows):
            failures.append(group+": variant level spread or duplicate WAV")
        groups[group] = dict(files=len(rows),duration_range_s=[min(v["duration_s"] for v in rows),max(v["duration_s"] for v in rows)],
                             true_peak_range_dbtp=[min(peaks),max(peaks)],
                             variant_loudness_spread_lu=round(spread,3),
                             mean_comparable_lufs=round(float(np.mean(levels)),3),
                             mean_delta_lu_vs_knock=round(float(np.mean(levels))-knock,3))
    for name in (*KNOCKS,HALL):
        refs[name]["sha256"] = digest(EXPORT/f"{name}.wav")
    report = dict(seed=SEED, export_count=len(result), export_bytes=sum(d["bytes"] for d in result.values()),
                  reference_levels=refs, tool_knock_mean_comparable_lufs=knock,groups=groups,
                  loudness_method="FFmpeg EBU R128 integrated loudness and true peak. Short clips zero-padded to the 400 ms analysis window only for comparable LUFS.",
                  loop_method="Periodic or wrapped synthesis. Measured PCM join and adjacent derivative against interior samples, plus 250 ms RMS on both sides.",
                  synthesis="Own procedural DSP, no recorded audio, text or speech models. Murmur has 32 independently timed vowel/breath carriers.",
                  listening="Subjective listening is an independent review step.",notes=notes,
                  failures=failures,passed=not failures,files=result)
    return buffers,report


def review_chart(buffers,report,work):
    os.environ.setdefault("MPLCONFIGDIR",str(work/"mpl"))
    from matplotlib import pyplot as plt
    from matplotlib.gridspec import GridSpec, GridSpecFromSubplotSpec
    plt.switch_backend("Agg")
    plt.rcParams.update({"font.family":"DejaVu Sans","font.size":7})
    fig = plt.figure(figsize=(16,14),facecolor="#15202a")
    fig.text(.055,.972,"ROOM AND CROWD SOUNDS",color="#eff7f9",fontsize=21,weight="bold")
    fig.text(.056,.949,"AUD-005   /   48 kHz mono PCM16   /   waveform and relative spectrum",
             color="#a8b8c5",fontsize=9)
    outer = GridSpec(5,4,figure=fig,left=.055,right=.968,top=.914,bottom=.051,hspace=.48,wspace=.31)
    for i,(name,x) in enumerate(buffers.items()):
        g = GridSpecFromSubplotSpec(2,1,subplot_spec=outer[i//4,i%4],height_ratios=[1,1.38],hspace=.09)
        wave = fig.add_subplot(g[0])
        spec = fig.add_subplot(g[1])
        entry = report["files"][name]
        duration = entry["duration_s"]
        wave.set_title(f"{name}   |   {duration:.3g} s",loc="left",fontsize=8,color="#e1edf0",pad=4)
        hop = max(1,len(x)//540)
        edges = np.arange(0,len(x),hop)
        wave.fill_between(edges/SR,np.minimum.reduceat(x,edges),np.maximum.reduceat(x,edges),color="#65e1ce",linewidth=0)
        wave.axhline(0,color="#7a96a5",alpha=.32,linewidth=.55)
        amplitude = max(abs(x)) * 1.09
        wave.set(ylim=(-amplitude,amplitude),yticks=[],xticks=[],xlim=(0,duration))
        frequencies, secs, Z = signal.stft(x,SR,nperseg=700,noverlap=560)
        power = 20*np.log10(np.maximum(abs(Z),1e-10))
        spec.pcolormesh(secs,frequencies,power-power.max(),vmin=-56,vmax=-6,shading="auto",cmap="magma",rasterized=True)
        spec.set(yscale="log",ylim=(80,10000),xlim=(0,duration),yticks=[100,1000,10000],
                 yticklabels=["100","1k","10k"],xticks=[0,duration*.5,duration],
                 xticklabels=["0",f"{duration*.5:.2g}",f"{duration:.3g}s"])
        spec.minorticks_off()
        spec.tick_params(colors="#b2c2d0",labelsize=6,pad=2,length=1)
        spec.text(.985,.965,f"{entry['comparable_lufs']:.1f} LUFS   {entry['true_peak_dbtp']:.1f} dBTP",
                  transform=spec.transAxes,ha="right",va="top",color="white",fontsize=6,
                  bbox=dict(facecolor="#15202a",edgecolor="none",alpha=.84,pad=2))
        for axis in (wave,spec):
            axis.set_facecolor("#202e39")
            for spine in axis.spines.values():
                spine.set_color("#526673")
                spine.set_linewidth(.5)
    fig.text(.755,.109,"4 loops   /   15 one-shots\nFrequency axis in Hz\nTime axis in seconds",
             fontsize=10,color="#a8b8c5",linespacing=1.6)
    fig.savefig(work/"waveform_spectrogram.png",dpi=155,facecolor=fig.get_facecolor())
    plt.close(fig)


def main():
    REVIEW.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="trainoro-room-sound-") as directory:
        work = Path(directory)
        buffers,report = build(work)
        checks = json.dumps(report,indent=2)+"\n"
        (REVIEW/"checks.json").write_text(checks)
        print(json.dumps({k:report[k] for k in ("export_count","export_bytes","groups","notes","failures","passed")},indent=2))
        if not report["passed"]:
            raise SystemExit(1)
        review_chart(buffers,report,work)
        for name in buffers:
            filename = f"{name}.wav"
            publish(work/filename,EXPORT/filename)
        (REVIEW/"waveform_spectrogram.png").write_bytes((work/"waveform_spectrogram.png").read_bytes())
        assert all(digest(EXPORT/f"{name}.wav")==value["sha256"] for name,value in report["files"].items())
        assert all(digest(EXPORT/f"{name}.wav")==data["sha256"] for name,data in report["reference_levels"].items())


if __name__=="__main__":
    main()
