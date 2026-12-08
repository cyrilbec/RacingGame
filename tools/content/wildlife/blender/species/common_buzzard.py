"""Buse variable : brun foncé dessus, dessous marbré clair à plastron, queue barrée."""
SPEC = dict(
    seed=27,
    body_len=0.28, body_rx=0.072, body_ry=0.068, stance_deg=30,
    leg_len=0.10, leg_r=0.011,
    neck_len=0.05, neck_r=0.024, neck_deg=45, neck_bend=0.01,
    head_len=0.07, head_r=0.029, head_ry=0.029, head_down_deg=12, head_pitch_deg=32,
    bill_len=0.035, bill_r=0.012, bill_flat=0.8, bill_down_deg=22, bill_curve=0.018,
    tail_len=0.19, tail_w=0.12,
    fly_neck=0.8, fly_head_down_deg=6, fly_leg_trail=0.08,
    wing_chord_root=0.23, wing_chord_tip=0.11, wing_lead=0.07, wing_sweep=0.04, wing_thick=0.016,
    zones=dict(
        body=dict(c=(214, 200, 182), c2=(96, 72, 56), axis="b", noise=0.07),
        neck=dict(c=(188, 170, 150), noise=0.06),
        head=dict(c=(100, 76, 58), noise=0.05),
        bill=dict(c=(70, 66, 60), noise=0.03),
        legs=dict(c=(224, 196, 90), noise=0.04),
        tail=dict(c=(120, 98, 80), noise=0.06),
        wing_top=dict(c=(92, 68, 52), c2=(116, 90, 68), axis="b", noise=0.07),
        wing_bot=dict(c=(228, 220, 206), tip=((60, 48, 42), 0.80), noise=0.06),
        wing_fold=dict(c=(96, 72, 54), noise=0.06),
    ),
)
