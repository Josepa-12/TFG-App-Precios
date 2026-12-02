package com.pricemap.sonido;

import android.content.Context;
import android.media.AudioManager;

/** Dice si el móvil está en silencio o vibración (historia 5.5). */
public final class PuenteSilencio {
    private PuenteSilencio() {}

    public static boolean estaEnSilencio() {
        try {
            Context contexto = com.unity3d.player.UnityPlayer.currentActivity;
            AudioManager audio = (AudioManager) contexto.getSystemService(Context.AUDIO_SERVICE);
            return audio == null || audio.getRingerMode() != AudioManager.RINGER_MODE_NORMAL;
        } catch (Throwable e) {
            return true;
        }
    }
}
