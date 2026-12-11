using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Sets the room's mood when the run moves (docs/specs/m5.2-ds-lookdev.md): linear fog in the place's colour, and the
    /// camera clears to the same colour so the arena edge fades into it. It also dresses the arena for the place
    /// (<see cref="RoomDressing"/>, docs/specs/m5.5-environment.md). On the RunDirector's GameObject.
    /// </summary>
    [RequireComponent(typeof(RunDirector))]
    public sealed class RoomAtmosphere : MonoBehaviour
    {
        private RunDirector director;

        /// <summary>The palette applied last.</summary>
        public RoomPalette Current { get; private set; } = RoomPalette.Default;
        /// <summary>The arena's dressing (the greybox while there is no <see cref="RoomSet.Active"/>).</summary>
        public RoomDressing Dressing { get; private set; }

        private void Awake()
        {
            director = GetComponent<RunDirector>();
            Dressing = new RoomDressing(gameObject.scene);
        }

        private void OnDestroy() => Dressing?.Clear();

        // OnEnable runs before RunDirector.Start, so the first run's RunStarted is caught.
        private void OnEnable()
        {
            director.RunStarted += HandleRunStarted;
            director.RoomStarted += HandleRoomStarted;
        }

        private void OnDisable()
        {
            director.RunStarted -= HandleRunStarted;
            director.RoomStarted -= HandleRoomStarted;
        }

        private void HandleRunStarted() => Apply(RoomPalette.RunStart);
        private void HandleRoomStarted(MapCard room) => Apply(RoomPalette.For(room.Kind));

        public void Apply(RoomPalette palette)
        {
            Current = palette;
            ApplyToScene(palette, Camera.main);
            Dressing?.Apply(palette.Place);
        }

        /// <summary>Writes the fog into RenderSettings and the camera's clear colour. Also used by the scene builder.</summary>
        public static void ApplyToScene(RoomPalette palette, Camera cam)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = palette.Fog;
            RenderSettings.fogStartDistance = palette.FogStart;
            RenderSettings.fogEndDistance = palette.FogEnd;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = palette.Fog;
            }
        }
    }
}
