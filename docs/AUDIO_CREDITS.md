# Crédits et ressources audio

Les ressources audio du projet proviennent de banques de sons
externes ainsi que de la génération d'effets sonores à l'aide
de l'intelligence artificielle.

### 1. Sources des ressources audio

- Pixabay : https://pixabay.com/sound-effects/search/victory%20game/
- Freesound : https://freesound.org/people/JiggleSticks/sounds/634951/
- ElevenLabs : https://elevenlabs.io/

### 2. Fichiers audio téléchargés

| Auteur | Titre du son | Fichier audio original | Ressource Godot |
|---|---|---|---|
| Universfield | Victory Fanfare | universfield-victory-fanfare-152480.mp3 | ambiance.tres |
| Freesound Community | Dumbfounded Pain | freesound_community-dumbfounded-pain-102130.mp3 | death.tres |
| Audioatlant | Pulse of Time – Action Countdown Trailer 20sec | audioatlant-pulse-of-time-action-countdown-trailer-20sec-573116.mp3 | countDown.tres |
| Freesound Community | Arcade Countdown | freesound_community-arcade-countdown-7007.mp3 | — |
| Tuomas Data | Game Countdown 62 | tuomas_data-game-countdown-62-199828.mp3 | — |
| Alphix | Game Over | alphix-game-over-417465.mp3 | gameOver.tres |
| Freesound Community | Squeak 002 | freesound_community-squeak-002-31515.mp3 | — |
| Geoffharvey | Silver Sparkles | geoffharvey-silver-sparkles-150619.mp3 | cheeseTaken.tres |
| Freesound Community | SFX Accent Eye Glitter Tinkle 1 | freesound_community-sfx-accent-eye-glitter-tinkle-1-6342.mp3 | — |
| Sound Garage | Cat Meow 8 FX | sound_garage-cat-meow-8-fx-306184.mp3 | meow.tres |
| Lumora Studios | Pixel Jump | lumora_studios-pixel-jump-319167.mp3 | — |
| Lev1noob | Small Animal Running Away | lev1noob-small-animal-running-away-426499.mp3 | — |

### 3. Fichiers audio générés par intelligence artificielle

**Outil utilisé :** ElevenLabs – Sound Effects

L'intelligence artificielle a été utilisée pour générer des
effets sonores adaptés à l'univers du jeu, notamment des
bruits de souris, de déplacement et de rebond.

| Outil | Description du son | Fichier audio généré |
|---|---|---|
| ElevenLabs | Son de rebond dynamique et ludique | ElevenLabs_Trampoline_bounce_sound,_energetic_and_playful.mp3 |
| ElevenLabs | Couinement de rat et de souris | ElevenLabs_rat_squeak,_mouse_squeak.mp3 |
| ElevenLabs | Couinements et déplacements rapides de souris | ElevenLabs_Mouse_squeak_and_scurrying_sounds.mp3 |

### 4. Intégration des ressources audio

Les ressources sonores sont intégrées dans Godot à l'aide
de ressources personnalisées AudioCue (.tres).

Ces ressources permettent de configurer individuellement :

- Le fichier audio associé (AudioStream).
- Le volume sonore (VolumeDb).
- La hauteur et la vitesse de lecture (PitchScale).

La gestion centralisée des musiques et des effets sonores
est assurée par les composants suivants :

- AudioManager.cs
- AudioCue.cs
- AudioPlayerPool.cs

### 5. Droits d'utilisation et licences

Les ressources audio externes demeurent la propriété de
leurs auteurs respectifs. Leur utilisation est soumise aux
conditions et aux licences des plateformes d'origine.

Les effets sonores générés avec ElevenLabs sont également
soumis aux conditions d'utilisation de cette plateforme.

Références relatives aux licences :

- Pixabay : https://pixabay.com/service/license-summary/
- Freesound : https://freesound.org/help/faq/
- ElevenLabs : https://elevenlabs.io/terms-of-use
