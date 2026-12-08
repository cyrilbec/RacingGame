"""Corneille mantelée : corps gris cendré, tête, gorge, ailes et queue noires, bec et pattes noirs."""
SPEC = dict(
    seed=26,
    body_len=0.20, body_rx=0.052, body_ry=0.054, stance_deg=24,
    leg_len=0.08, leg_r=0.008,
    neck_len=0.05, neck_r=0.022, neck_deg=55, neck_bend=0.01,
    head_len=0.06, head_r=0.026, head_ry=0.027, head_down_deg=6, head_pitch_deg=30,
    bill_len=0.05, bill_r=0.013, bill_flat=0.85, bill_down_deg=8, bill_curve=0.005,
    tail_len=0.12, tail_w=0.09,
    fly_neck=0.9, fly_head_down_deg=4, fly_leg_trail=0.06,
    wing_chord_root=0.15, wing_chord_tip=0.07, wing_lead=0.04, wing_sweep=0.03, wing_thick=0.012,
    zones=dict(
        body=dict(c=(142, 142, 146), c2=(112, 112, 118), noise=0.05),
        neck=dict(c=(24, 24, 28), noise=0.05),
        head=dict(c=(18, 18, 22), noise=0.05),
        bill=dict(c=(16, 16, 18), noise=0.03),
        legs=dict(c=(20, 20, 22), noise=0.03),
        tail=dict(c=(20, 20, 26), noise=0.05),
        wing_top=dict(c=(26, 26, 32), noise=0.06),
        wing_bot=dict(c=(22, 22, 28), noise=0.05),
        wing_fold=dict(c=(26, 26, 32), noise=0.06),
    ),
)
