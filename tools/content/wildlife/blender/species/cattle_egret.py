"""Aigrette garde-boeufs : plumage blanc, tête et cou chamois, bec jaune, pattes sombres."""
SPEC = dict(
    seed=12,
    body_len=0.21, body_rx=0.05, body_ry=0.056, stance_deg=34,
    leg_len=0.16, leg_r=0.007,
    neck_len=0.17, neck_r=0.014, neck_deg=62, neck_bend=0.03,
    head_len=0.055, head_r=0.021, head_ry=0.022, head_down_deg=6, head_pitch_deg=35,
    bill_len=0.065, bill_r=0.011, bill_flat=0.75, bill_down_deg=8, bill_curve=0.004,
    tail_len=0.05, tail_w=0.06,
    fly_neck=0.45, fly_head_down_deg=4, fly_leg_trail=0.16,
    wing_chord_root=0.15, wing_chord_tip=0.07, wing_lead=0.05, wing_sweep=0.03, wing_thick=0.011,
    zones=dict(
        body=dict(c=(252, 252, 250), c2=(238, 236, 230), noise=0.03),
        neck=dict(c=(246, 232, 204), noise=0.03),
        head=dict(c=(244, 218, 168), noise=0.04),
        bill=dict(c=(240, 200, 44), noise=0.03),
        legs=dict(c=(82, 72, 44), noise=0.04),
        tail=dict(c=(250, 250, 246), noise=0.03),
        wing_top=dict(c=(252, 252, 250), noise=0.03),
        wing_bot=dict(c=(246, 246, 242), noise=0.03),
        wing_fold=dict(c=(250, 250, 247), noise=0.03),
    ),
)
