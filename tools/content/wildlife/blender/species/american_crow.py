"""Corneille d'Amérique : entièrement noire à reflets bleutés, bec fort, pattes noires."""
SPEC = dict(
    seed=23,
    body_len=0.20, body_rx=0.052, body_ry=0.054, stance_deg=24,
    leg_len=0.08, leg_r=0.008,
    neck_len=0.05, neck_r=0.022, neck_deg=55, neck_bend=0.01,
    head_len=0.06, head_r=0.026, head_ry=0.027, head_down_deg=6, head_pitch_deg=30,
    bill_len=0.05, bill_r=0.013, bill_flat=0.85, bill_down_deg=8, bill_curve=0.005,
    tail_len=0.12, tail_w=0.09,
    fly_neck=0.9, fly_head_down_deg=4, fly_leg_trail=0.06,
    wing_chord_root=0.15, wing_chord_tip=0.07, wing_lead=0.04, wing_sweep=0.03, wing_thick=0.012,
    zones=dict(
        body=dict(c=(24, 24, 30), c2=(14, 14, 20), noise=0.08),
        neck=dict(c=(22, 24, 32), noise=0.08),
        head=dict(c=(20, 20, 26), noise=0.07),
        bill=dict(c=(16, 16, 18), noise=0.03),
        legs=dict(c=(18, 18, 20), noise=0.03),
        tail=dict(c=(20, 22, 30), noise=0.06),
        wing_top=dict(c=(26, 28, 38), c2=(14, 14, 20), axis="b", noise=0.08),
        wing_bot=dict(c=(18, 18, 24), noise=0.06),
        wing_fold=dict(c=(24, 26, 36), noise=0.07),
    ),
)
