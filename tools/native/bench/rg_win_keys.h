/* Table position physique -> code RG_KEY_* (contrat-natif.md, « Touches »).
 * Elle designe des POSITIONS de touche, pas des caracteres : scan est le code de balayage (jeu 1) de la touche qui porte
 * ce nom sur un clavier QWERTY americain (0xE000 | code pour une touche etendue). rg_win_vk_from_key le traduit en code
 * virtuel de la disposition active (AZERTY : la position « Q » americaine rend VK_A). Reutilisee par Unreal. */
#ifndef RG_WIN_KEYS_H
#define RG_WIN_KEYS_H

#include <windows.h>
#include <stdint.h>
#include "rg_keys.h"

struct rg_win_key { int scan; int32_t rg; };

static const rg_win_key rg_win_key_table[] = {
    {0x1E, RG_KEY_A}, {0x30, RG_KEY_B}, {0x2E, RG_KEY_C}, {0x20, RG_KEY_D}, {0x12, RG_KEY_E}, {0x21, RG_KEY_F},
    {0x22, RG_KEY_G}, {0x23, RG_KEY_H}, {0x17, RG_KEY_I}, {0x24, RG_KEY_J}, {0x25, RG_KEY_K}, {0x26, RG_KEY_L},
    {0x32, RG_KEY_M}, {0x31, RG_KEY_N}, {0x18, RG_KEY_O}, {0x19, RG_KEY_P}, {0x10, RG_KEY_Q}, {0x13, RG_KEY_R},
    {0x1F, RG_KEY_S}, {0x14, RG_KEY_T}, {0x16, RG_KEY_U}, {0x2F, RG_KEY_V}, {0x11, RG_KEY_W}, {0x2D, RG_KEY_X},
    {0x15, RG_KEY_Y}, {0x2C, RG_KEY_Z}, {0x02, RG_KEY_1}, {0x03, RG_KEY_2}, {0x04, RG_KEY_3}, {0x05, RG_KEY_4},
    {0x06, RG_KEY_5}, {0x07, RG_KEY_6}, {0x08, RG_KEY_7}, {0x09, RG_KEY_8}, {0x0A, RG_KEY_9}, {0x0B, RG_KEY_0},
    {0x39, RG_KEY_SPACE}, {0x01, RG_KEY_ESCAPE}, {0x0F, RG_KEY_TAB}, {0x0E, RG_KEY_BACKSPACE}, {0x1C, RG_KEY_ENTER}, {0xE04B, RG_KEY_LEFT},
    {0xE048, RG_KEY_UP}, {0xE04D, RG_KEY_RIGHT}, {0xE050, RG_KEY_DOWN}, {0xE047, RG_KEY_HOME}, {0xE04F, RG_KEY_END}, {0xE049, RG_KEY_PAGE_UP},
    {0xE051, RG_KEY_PAGE_DOWN}, {0x2A, RG_KEY_SHIFT}, {0x1D, RG_KEY_CTRL}, {0x38, RG_KEY_ALT}, {0x3B, RG_KEY_F1}, {0x3C, RG_KEY_F2},
    {0x3D, RG_KEY_F3}, {0x3E, RG_KEY_F4}, {0x3F, RG_KEY_F5}, {0x40, RG_KEY_F6}, {0x41, RG_KEY_F7}, {0x42, RG_KEY_F8},
    {0x43, RG_KEY_F9}, {0x44, RG_KEY_F10}, {0x57, RG_KEY_F11}, {0x58, RG_KEY_F12}, {0x4A, RG_KEY_KP_SUBTRACT}, {0x4E, RG_KEY_KP_ADD},
};
static const int rg_win_key_count = (int)(sizeof rg_win_key_table / sizeof rg_win_key_table[0]);

/* Entree d'index donne de la table, pour le parcours (Unreal) ; 0 hors table. */
static inline int rg_win_vk_at(int index) {
    if (index < 0 || index >= rg_win_key_count) return 0;
    return (int)MapVirtualKeyW((UINT)rg_win_key_table[index].scan, MAPVK_VSC_TO_VK_EX);
}
/* Code RG_KEY_* -> code virtuel de cette position dans la disposition active ; 0 si inconnu. */
static inline int rg_win_vk_from_key(int32_t rg) {
    for (const rg_win_key& k : rg_win_key_table) if (k.rg == rg) return (int)MapVirtualKeyW((UINT)k.scan, MAPVK_VSC_TO_VK_EX);
    return 0;
}
/* lParam de WM_KEYDOWN (balayage, bit 24 = etendue) -> code RG_KEY_* ; 0 si inconnu. */
static inline int32_t rg_win_key_from_lparam(LPARAM l) {
    int scan = (int)((l >> 16) & 0xFF) | ((l & (1 << 24)) ? 0xE000 : 0);
    for (const rg_win_key& k : rg_win_key_table) if (k.scan == scan) return k.rg;
    return 0;
}

#endif
