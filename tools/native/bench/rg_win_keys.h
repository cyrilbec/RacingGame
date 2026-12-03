/* Table touche Windows (VK_*) -> code RG_KEY_* (contrat-banc.md). Reutilisee par Unreal (prompt 08). */
#ifndef RG_WIN_KEYS_H
#define RG_WIN_KEYS_H

#include <windows.h>
#include <stdint.h>
#include "rg_keys.h"

struct rg_win_key { int vk; int32_t rg; };

static const rg_win_key rg_win_key_table[] = {
    {'A', RG_KEY_A}, {'B', RG_KEY_B}, {'C', RG_KEY_C}, {'D', RG_KEY_D}, {'E', RG_KEY_E}, {'F', RG_KEY_F},
    {'G', RG_KEY_G}, {'H', RG_KEY_H}, {'I', RG_KEY_I}, {'J', RG_KEY_J}, {'K', RG_KEY_K}, {'L', RG_KEY_L},
    {'M', RG_KEY_M}, {'N', RG_KEY_N}, {'O', RG_KEY_O}, {'P', RG_KEY_P}, {'Q', RG_KEY_Q}, {'R', RG_KEY_R},
    {'S', RG_KEY_S}, {'T', RG_KEY_T}, {'U', RG_KEY_U}, {'V', RG_KEY_V}, {'W', RG_KEY_W}, {'X', RG_KEY_X},
    {'Y', RG_KEY_Y}, {'Z', RG_KEY_Z},
    {'0', RG_KEY_0}, {'1', RG_KEY_1}, {'2', RG_KEY_2}, {'3', RG_KEY_3}, {'4', RG_KEY_4},
    {'5', RG_KEY_5}, {'6', RG_KEY_6}, {'7', RG_KEY_7}, {'8', RG_KEY_8}, {'9', RG_KEY_9},
    {VK_SPACE, RG_KEY_SPACE}, {VK_ESCAPE, RG_KEY_ESCAPE}, {VK_TAB, RG_KEY_TAB}, {VK_BACK, RG_KEY_BACKSPACE},
    {VK_RETURN, RG_KEY_ENTER}, {VK_LEFT, RG_KEY_LEFT}, {VK_UP, RG_KEY_UP}, {VK_RIGHT, RG_KEY_RIGHT},
    {VK_DOWN, RG_KEY_DOWN}, {VK_SHIFT, RG_KEY_SHIFT}, {VK_CONTROL, RG_KEY_CTRL}, {VK_MENU, RG_KEY_ALT},
    {VK_F1, RG_KEY_F1}, {VK_F2, RG_KEY_F2}, {VK_F3, RG_KEY_F3}, {VK_F4, RG_KEY_F4}, {VK_F5, RG_KEY_F5},
    {VK_F6, RG_KEY_F6}, {VK_F7, RG_KEY_F7}, {VK_F8, RG_KEY_F8}, {VK_F9, RG_KEY_F9}, {VK_F10, RG_KEY_F10},
    {VK_F11, RG_KEY_F11}, {VK_F12, RG_KEY_F12},
    {VK_SUBTRACT, RG_KEY_KP_SUBTRACT}, {VK_ADD, RG_KEY_KP_ADD},
};

/* Code RG_KEY_* -> touche Windows ; 0 si inconnu. */
static inline int rg_win_vk_from_key(int32_t rg) {
    for (const rg_win_key& k : rg_win_key_table) if (k.rg == rg) return k.vk;
    return 0;
}
/* Touche Windows -> code RG_KEY_* ; 0 si inconnu. */
static inline int32_t rg_win_key_from_vk(int vk) {
    for (const rg_win_key& k : rg_win_key_table) if (k.vk == vk) return k.rg;
    return 0;
}

#endif
