"""Pigeon biset : gris bleuté, cou irisé vert-violet, double barre alaire sombre, pattes rouges."""
SPEC = dict(
    seed=22,
    body_len=0.19, body_rx=0.052, body_ry=0.055, stance_deg=20,
    leg_len=0.045, leg_r=0.005,
    neck_len=0.04, neck_r=0.02, neck_deg=60, neck_bend=0.008,
    head_len=0.045, head_r=0.022, head_ry=0.022, head_down_deg=6, head_pitch_deg=28,
    bill_len=0.022, bill_r=0.007, bill_flat=0.8, bill_down_deg=6, bill_curve=0.003,
    tail_len=0.11, tail_w=0.08,
    fly_neck=0.9, fly_head_down_deg=3, fly_leg_trail=0.04,
    wing_chord_root=0.13, wing_chord_tip=0.06, wing_lead=0.04, wing_sweep=0.02, wing_thick=0.01,
    zones=dict(
        body=dict(c=(122, 130, 146), c2=(96, 102, 118), noise=0.05),
        neck=dict(c=(70, 110, 112), c2=(110, 80, 130), axis="b", noise=0.06),
        head=dict(c=(112, 120, 136), noise=0.04),
        bill=dict(c=(60, 58, 62), noise=0.03),
        legs=dict(c=(200, 70, 80), noise=0.04),
        tail=dict(c=(70, 74, 88), noise=0.04),
        wing_top=dict(c=(130, 138, 152), tip=((54, 58, 70), 0.85), noise=0.05),
        wing_bot=dict(c=(150, 156, 168), tip=((54, 58, 70), 0.85), noise=0.04),
        wing_fold=dict(c=(130, 138, 152), tip=((46, 48, 60), 0.80), tip_axis="b", noise=0.05),
    ),
)
