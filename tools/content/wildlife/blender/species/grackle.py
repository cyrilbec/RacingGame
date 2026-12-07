"""Quiscale : petit oiseau noir à reflets bleu-violet, longue queue en quille, bec fin sombre."""
SPEC = dict(
    seed=13,
    body_len=0.15, body_rx=0.036, body_ry=0.039, stance_deg=22,
    leg_len=0.07, leg_r=0.005,
    neck_len=0.06, neck_r=0.017, neck_deg=55, neck_bend=0.01,
    head_len=0.045, head_r=0.02, head_ry=0.02, head_down_deg=6, head_pitch_deg=30,
    bill_len=0.045, bill_r=0.0085, bill_flat=0.8, bill_down_deg=4, bill_curve=0.004,
    tail_len=0.15, tail_w=0.06,
    fly_neck=0.9, fly_head_down_deg=3, fly_leg_trail=0.05,
    wing_chord_root=0.10, wing_chord_tip=0.045, wing_lead=0.03, wing_sweep=0.02, wing_thick=0.008,
    zones=dict(
        body=dict(c=(34, 34, 56), c2=(18, 18, 24), noise=0.10),
        neck=dict(c=(30, 44, 58), noise=0.10),
        head=dict(c=(34, 26, 62), noise=0.10),
        bill=dict(c=(22, 22, 24), noise=0.04),
        legs=dict(c=(24, 22, 24), noise=0.04),
        tail=dict(c=(22, 24, 34), noise=0.08),
        wing_top=dict(c=(30, 30, 44), c2=(46, 40, 70), axis="b", noise=0.10),
        wing_bot=dict(c=(24, 24, 32), noise=0.08),
        wing_fold=dict(c=(30, 30, 46), noise=0.08),
    ),
)
