"""Buse à queue rousse : dessus brun, dessous clair à ceinture de flancs sombre, queue rousse."""
SPEC = dict(
    seed=24,
    body_len=0.30, body_rx=0.075, body_ry=0.07, stance_deg=30,
    leg_len=0.10, leg_r=0.011,
    neck_len=0.05, neck_r=0.024, neck_deg=45, neck_bend=0.01,
    head_len=0.07, head_r=0.03, head_ry=0.03, head_down_deg=12, head_pitch_deg=32,
    bill_len=0.04, bill_r=0.012, bill_flat=0.8, bill_down_deg=22, bill_curve=0.02,
    tail_len=0.20, tail_w=0.13,
    fly_neck=0.8, fly_head_down_deg=6, fly_leg_trail=0.08,
    wing_chord_root=0.24, wing_chord_tip=0.12, wing_lead=0.07, wing_sweep=0.04, wing_thick=0.016,
    zones=dict(
        body=dict(c=(236, 226, 210), c2=(120, 90, 66), axis="b", noise=0.05),
        neck=dict(c=(222, 210, 190), noise=0.05),
        head=dict(c=(110, 80, 58), noise=0.05),
        bill=dict(c=(60, 58, 56), noise=0.03),
        legs=dict(c=(226, 200, 90), noise=0.04),
        tail=dict(c=(176, 90, 50), noise=0.05),
        wing_top=dict(c=(98, 72, 54), c2=(130, 98, 72), axis="b", noise=0.07),
        wing_bot=dict(c=(238, 230, 216), tip=((70, 56, 46), 0.80), noise=0.05),
        wing_fold=dict(c=(104, 76, 56), noise=0.06),
    ),
)
