"""Ibis blanc : plumage blanc, bout des ailes noir, face et bec rouges (bec long et courbé vers le bas), pattes roses."""
SPEC = dict(
    seed=11,
    body_len=0.24, body_rx=0.062, body_ry=0.068, stance_deg=28,
    leg_len=0.21, leg_r=0.008,
    neck_len=0.16, neck_r=0.021, neck_deg=72, neck_bend=0.02,
    head_len=0.06, head_r=0.026, head_ry=0.027, head_down_deg=8, head_pitch_deg=40,
    bill_len=0.13, bill_r=0.012, bill_flat=0.7, bill_down_deg=18, bill_curve=0.05,
    tail_len=0.05, tail_w=0.07,
    fly_neck=0.75, fly_head_down_deg=4, fly_leg_trail=0.20,
    wing_chord_root=0.17, wing_chord_tip=0.07, wing_lead=0.05, wing_sweep=0.03, wing_thick=0.012,
    zones=dict(
        body=dict(c=(250, 250, 247), c2=(231, 229, 222), noise=0.03),
        neck=dict(c=(250, 250, 247), noise=0.03),
        head=dict(c=(224, 76, 66), noise=0.05),
        bill=dict(c=(222, 84, 66), c2=(150, 44, 38), axis="b", edge=(0.55, 1.0), noise=0.03),
        legs=dict(c=(228, 96, 92), noise=0.04),
        tail=dict(c=(246, 246, 242), noise=0.03),
        wing_top=dict(c=(250, 250, 247), tip=((22, 22, 28), 0.78), noise=0.03),
        wing_bot=dict(c=(246, 246, 242), tip=((30, 30, 36), 0.78), noise=0.03),
        wing_fold=dict(c=(248, 248, 244), tip=((24, 24, 30), 0.80), tip_axis="b", noise=0.03),
    ),
)
