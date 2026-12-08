"""Étourneau : plumage sombre irisé moucheté de clair, bec court jaune, queue courte."""
SPEC = dict(
    seed=25,
    body_len=0.10, body_rx=0.030, body_ry=0.032, stance_deg=24,
    leg_len=0.035, leg_r=0.0045,
    neck_len=0.025, neck_r=0.014, neck_deg=55, neck_bend=0.006,
    head_len=0.03, head_r=0.016, head_ry=0.016, head_down_deg=5, head_pitch_deg=28,
    bill_len=0.025, bill_r=0.006, bill_flat=0.8, bill_down_deg=3, bill_curve=0.002,
    tail_len=0.05, tail_w=0.04,
    fly_neck=0.9, fly_head_down_deg=3, fly_leg_trail=0.03,
    wing_chord_root=0.07, wing_chord_tip=0.035, wing_lead=0.02, wing_sweep=0.015, wing_thick=0.007,
    zones=dict(
        body=dict(c=(40, 42, 56), c2=(120, 116, 100), noise=0.14),
        neck=dict(c=(36, 50, 60), noise=0.10),
        head=dict(c=(34, 40, 58), noise=0.08),
        bill=dict(c=(230, 200, 70), noise=0.03),
        legs=dict(c=(150, 90, 80), noise=0.04),
        tail=dict(c=(40, 38, 40), noise=0.06),
        wing_top=dict(c=(48, 40, 38), c2=(100, 82, 60), axis="b", noise=0.12),
        wing_bot=dict(c=(42, 38, 38), noise=0.06),
        wing_fold=dict(c=(46, 40, 40), noise=0.10),
    ),
)
