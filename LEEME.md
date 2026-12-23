# Amongus 3D

Juego tipo Among Us en primera persona, online y con voz de proximidad.

## Jugar

- **En Unity:** abre `Assets/Scenes/Juego.unity` y dale a Play.
- **Con amigos:** pásales completa la carpeta `Amongus 3D Juego` que está en Descargas (es una copia de `Builds/Amongus 3D`). Todos necesitan la misma versión.
- Para volver a crear el ejecutable: menú **Impostor3D > Crear ejecutable para Windows**.

### Android

- El APK está en Descargas, en `Amongus 3D Android`, con su guía. Necesita Android 8 o más nuevo de 64 bits. Entra a las mismas salas que la versión de PC.
- Para volver a crearlo hace falta el Unity con Android, que está en `M:\Unity\6000.7.1f1` (el de `C:` no lo tiene). Abre el proyecto con ese y usa **Impostor3D > Crear APK para Android**.
- Está firmado con la clave de pruebas de Unity: sirve para pasarlo entre amigos, no para subirlo a Google Play.
- No se ha probado en un celular de verdad. Los controles táctiles y la voz se probaron con la versión de celular corriendo en la PC.

### Linux

No hay versión propia: se abre la de Windows con Wine o Proton. Las letras van dentro del juego (`Assets/Resources/Fuentes`), porque ahí no existe la Arial de Windows. Falta confirmarlo en un Linux real.

### Salas

| Botón | Código | Qué hace falta |
|---|---|---|
| RED LOCAL → Crear sala | 7 letras | Estar en la misma red, o en la misma VPN (Radmin VPN, Hamachi...). Si tienes varias redes, "Cambiar red" elige cuál va en el código. |
| JUGAR EN LÍNEA → Crear sala | 6 caracteres | Tener internet. El proyecto ya está conectado a Unity Cloud. |

La primera vez que crees una sala, Windows puede preguntar si permites el juego en la red.

Con 4 o más jugadores hay partida normal. Con menos es modo práctica: no termina por número de jugadores.

### La nave (sala de espera)

Todos aparecen en la nave y se ven entre ellos. El anfitrión empieza con Enter o desde el menú; hay 5 segundos de cuenta atrás, que se cancela si alguien entra o sale.

- **Tab** abre el menú: Sala, Personalizar, Ajustes y Papeles. Solo el anfitrión puede cambiar los ajustes.
- La laptop, los sombreros y la pantalla de ajustes de la nave también se usan con **E**.
- **O** cambia entre primera y tercera persona (también en la partida); **C** copia el código.
- Personalizar tiene color, 23 sombreros, 11 viseras, 13 trajes, 8 mascotas, 9 placas de votación y 7 formas de caminar. Lo ven todos y se guarda en tu equipo.

### Escáner

Es la única tarea visual. Tu personaje camina solo hasta el círculo de Enfermería, sube y se escanea 10 segundos. Es de uno en uno. Si el anfitrión apaga "Tarea visual", los demás no ven el efecto.

### Unity Cloud

Las salas por internet usan **Unity Relay**, en el proyecto `Impostor3D` de [cloud.unity.com](https://cloud.unity.com). Relay tiene un límite gratuito: revisa ahí el uso y los precios si va a jugar mucha gente.

## Puertas, cámaras y Administración

- **Puertas:** el impostor abre el mapa (Tab) y pulsa "Puertas" en una sala. Se cierran 10 segundos y esa sala espera 30 para repetir. No se puede durante el sabotaje del reactor o del oxígeno.
- **Cámaras:** en Seguridad. Se ven 4 pasillos. La luz roja de las cámaras parpadea cuando alguien mira.
- **Administración:** la mesa muestra cuánta gente hay en cada sala, sin decir quién. Los cuerpos también cuentan.
- El sabotaje de comunicaciones deja sin señal las cámaras y la mesa.

## Papeles

| Tripulación | Qué hace |
|---|---|
| Ingeniero | Usa las ventilaciones |
| Científico | Ve los signos vitales |
| Ángel guardián | Al morir, protege a un vivo |
| Rastreador | Sigue a un jugador en el mapa y en pantalla |
| Alborotador | Si lo matan, todos ven dónde pasó |
| Detective | Examina cuerpos (G) e interroga: le dicen en qué sala estaba cada uno |

| Impostores | Qué hace |
|---|---|
| Cambiaformas | Toma el aspecto de otro |
| Fantasma | Se vuelve invisible un rato; no puede matar así |
| Víbora | El cuerpo que deja se disuelve |

La cantidad, la probabilidad y los tiempos de cada uno se cambian en la nave, en la pestaña "Papeles".

## Sonidos

Están en `Assets/Resources/Sonidos`. Para cambiar uno, reemplaza el archivo con el mismo nombre (por ejemplo `matar.wav`) y vuelve a crear el ejecutable. Los que no tienen archivo los genera `Assets/Scripts/Juego/Sfx.cs`. El volumen se cambia en Opciones.

Los audios salen de los videos de Among Us que pasaste y son de sus dueños: sirven para jugar entre amigos. Si algún día publicas o vendes el juego, cámbialos por otros.

## Controles

| Tecla | Acción |
|---|---|
| WASD y mouse | Moverse y mirar |
| E | Usar: tareas, arreglos, botón de emergencia, cámaras, mesa de Administración |
| R | Reportar un cuerpo |
| Q | Matar |
| F | Ventilación (1, 2 y 3 para cambiar de rejilla) |
| G | Habilidad del papel |
| Tab | Mapa y sabotajes; en la nave, el menú de la sala |
| M / V | Apagar el micrófono / hablar si está en "mantener V" |
| O | Cambiar de perspectiva |
| Esc | Opciones |

## Dónde está cada cosa

- `Assets/Scripts/Juego/Defs.cs`: ajustes, papeles, tareas y posición de cada una en el mapa.
- `Assets/Scripts/Juego/GameServer.cs`: las reglas. Las decide el anfitrión.
- `Assets/Scripts/Juego/Minigames.cs`: los minijuegos.
- `Assets/Scripts/Juego/Scenes.cs`: animaciones (papel, reunión urgente, cadáver, muertes, expulsión y final).
- `Assets/Scripts/Juego/Stage.cs`: el estudio 3D donde posa el personaje. `Paint.cs`: los dibujos.
- `Assets/Scripts/Juego/GameUi.cs`: las pantallas. `LobbyPanel.cs`: el menú de la nave.
- `Assets/Scripts/Juego/Cosmetics.cs`: sombreros, viseras, trajes, mascotas y placas.
- `Assets/Mapas/Nave`: tu mapa de la nave, convertido para Unity.
- `Assets/Editor/GameSceneBuilder.cs`: arma `Juego.unity`. Si cambias posiciones de tareas en `Defs.cs`, usa **Impostor3D > Crear escena del juego online** (borra los cambios hechos a mano en esa escena).
