"""Goéland d'Heermann/occidental : tête et corps blancs, manteau gris ardoise, bec jaune à tache rouge, pattes roses."""
SPEC = dict(
    seed=21,
    body_len=0.30, body_rx=0.08, body_ry=0.082, stance_deg=22,
    leg_len=0.10, leg_r=0.008,
    neck_len=0.08, neck_r=0.027, neck_deg=55, neck_bend=0.01,
    head_len=0.08, head_r=0.032, head_ry=0.033, head_down_deg=6, head_pitch_deg=30,
    bill_len=0.065, bill_r=0.014, bill_flat=0.8, bill_down_deg=8, bill_curve=0.006,
    tail_len=0.10, tail_w=0.10,
    fly_neck=0.85, fly_head_down_deg=4, fly_leg_trail=0.08,
    wing_chord_root=0.17, wing_chord_tip=0.07, wing_lead=0.05, wing_sweep=0.05, wing_thick=0.012,
    zones=dict(
        body=dict(c=(246, 246, 244), c2=(226, 226, 224), noise=0.03),
        neck=dict(c=(246, 246, 244), noise=0.03),
        head=dict(c=(248, 248, 246), noise=0.03),
        bill=dict(c=(236, 196, 52), c2=(210, 60, 44), axis="b", edge=(0.85, 1.0), noise=0.03),
        legs=dict(c=(226, 140, 140), noise=0.04),
        tail=dict(c=(248, 248, 246), noise=0.03),
        wing_top=dict(c=(92, 100, 112), tip=((20, 20, 24), 0.85), noise=0.04),
        wing_bot=dict(c=(236, 236, 234), tip=((28, 28, 32), 0.85), noise=0.03),
        wing_fold=dict(c=(92, 100, 112), tip=((20, 20, 24), 0.80), tip_axis="b", noise=0.04),
    ),
)
