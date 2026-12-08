"""Urubu à tête rouge : brun-noir, tête nue rouge, bec ivoire, grandes ailes à rémiges grises dessous."""
SPEC = dict(
    seed=14,
    body_len=0.30, body_rx=0.07, body_ry=0.062, stance_deg=15,
    leg_len=0.12, leg_r=0.012,
    neck_len=0.08, neck_r=0.02, neck_deg=45, neck_bend=0.015,
    head_len=0.06, head_r=0.018, head_ry=0.02, head_down_deg=10, head_pitch_deg=35,
    bill_len=0.04, bill_r=0.011, bill_flat=0.8, bill_down_deg=14, bill_curve=0.014,
    tail_len=0.20, tail_w=0.13,
    fly_neck=0.8, fly_head_down_deg=6, fly_leg_trail=0.10,
    wing_chord_root=0.38, wing_chord_tip=0.20, wing_lead=0.14, wing_sweep=0.04, wing_thick=0.02,
    zones=dict(
        body=dict(c=(62, 46, 36), c2=(46, 34, 28), noise=0.06),
        neck=dict(c=(52, 42, 36), noise=0.06),
        head=dict(c=(196, 52, 46), noise=0.07),
        bill=dict(c=(232, 222, 198), noise=0.03),
        legs=dict(c=(226, 202, 192), noise=0.04),
        tail=dict(c=(42, 34, 30), noise=0.05),
        wing_top=dict(c=(52, 40, 32), c2=(78, 62, 50), axis="b", edge=(0.4, 1.0), noise=0.07),
        wing_bot=dict(c=(48, 38, 32), c2=(150, 148, 152), axis="b", edge=(0.35, 0.7), noise=0.06),
        wing_fold=dict(c=(58, 44, 34), noise=0.06),
    ),
)
