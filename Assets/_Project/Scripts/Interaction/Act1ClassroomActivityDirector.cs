using System.Collections.Generic;
using UnityEngine;

namespace CrisisVR
{
    /// <summary>
    /// Coordina interacciones sociales y trabajo colaborativo entre los 14 estudiantes sentados de Acto 1.
    /// Escoge parejas y pequeños grupos según su ubicación real en el aula para conversar, señalar pantallas
    /// y trabajar alrededor de una laptop compartida, con tiempos escalonados y sin sincronización artificial.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Act1ClassroomActivityDirector : MonoBehaviour
    {
        struct SocialGroup
        {
            public Act1StudentSeatedPosture[] members;
            public int hostIndex;
            public bool allowSharedLaptop;
            public float nextEligibleTime;
        }

        [Header("Ritmo de interacciones")]
        [SerializeField] Vector2 groupCooldownRange = new Vector2(8f, 16f);
        [SerializeField, Min(1)] int maxConcurrentSocialGroups = 3;
        [SerializeField, Range(0f, 1f)] float sharedLaptopChance = 0.55f;

        readonly List<SocialGroup> groups = new List<SocialGroup>(8);
        readonly Dictionary<int, Act1StudentSeatedPosture> bySeatKey = new Dictionary<int, Act1StudentSeatedPosture>(16);
        float scanTimer;

        void Start()
        {
            BuildGroups();
            scanTimer = Random.Range(1.2f, 2.5f);
        }

        void BuildGroups()
        {
            groups.Clear();
            bySeatKey.Clear();

            var students = FindObjectsByType<Act1StudentSeatedPosture>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < students.Length; i++)
            {
                var s = students[i];
                var rm = s.GetComponent<Act1StudentReturnMotion>();
                if (rm != null)
                {
                    int key = SeatKey(rm.Row, rm.Column);
                    bySeatKey[key] = s;
                }
            }

            // Fila 1: pareja izquierda (Alumno_01 y Alumno_02)
            AddGroup(true, 0, SeatKey(1, 1), SeatKey(1, 2));
            // Fila 2: trío colaborativo alrededor de Laptop_2_2 (Alumno_04, Alumno_05, Alumno_06)
            AddGroup(true, 1, SeatKey(2, 1), SeatKey(2, 2), SeatKey(2, 3));
            // Columna derecha: consulta entre fila 1 y fila 2 (Alumno_03 y Alumno_07)
            AddGroup(false, 0, SeatKey(1, 5), SeatKey(2, 5));
            // Columna izquierda: consulta rápida fila 2 y fila 3 (Alumno_04 y Alumno_08)
            AddGroup(false, 0, SeatKey(2, 1), SeatKey(3, 1));
            // Fila 3: grupo colaborativo (Alumno_09, Alumno_10, Alumno_11)
            AddGroup(true, 1, SeatKey(3, 3), SeatKey(3, 4), SeatKey(3, 5));
            // Fila 4: trío colaborativo alrededor de Laptop_4_3 (Alumno_12, Alumno_13, Alumno_14)
            AddGroup(true, 1, SeatKey(4, 2), SeatKey(4, 3), SeatKey(4, 4));
        }

        static int SeatKey(int row, int col) => row * 10 + col;

        void AddGroup(bool allowSharedLaptop, int hostIndex, params int[] keys)
        {
            var found = new List<Act1StudentSeatedPosture>(keys.Length);
            for (int i = 0; i < keys.Length; i++)
            {
                if (bySeatKey.TryGetValue(keys[i], out var s) && s != null)
                    found.Add(s);
            }
            if (found.Count < 2) return;

            groups.Add(new SocialGroup
            {
                members = found.ToArray(),
                hostIndex = Mathf.Clamp(hostIndex, 0, found.Count - 1),
                allowSharedLaptop = allowSharedLaptop,
                nextEligibleTime = Time.time + Random.Range(2f, 9f)
            });
        }

        void Update()
        {
            if (groups.Count == 0) return;

            scanTimer -= Time.deltaTime;
            if (scanTimer > 0f) return;
            scanTimer = 0.6f;

            float now = Time.time;
            int activeSocialCount = CountActiveSocialGroups();
            if (activeSocialCount >= maxConcurrentSocialGroups) return;

            // Recorre en orden aleatorio ligero para no favorecer siempre al primer grupo
            int start = Random.Range(0, groups.Count);
            for (int offset = 0; offset < groups.Count; offset++)
            {
                int idx = (start + offset) % groups.Count;
                SocialGroup g = groups[idx];
                if (now < g.nextEligibleTime) continue;

                if (TryStartGroupInteraction(g))
                {
                    g.nextEligibleTime = now + Random.Range(groupCooldownRange.x, groupCooldownRange.y);
                    groups[idx] = g;
                    activeSocialCount++;
                    if (activeSocialCount >= maxConcurrentSocialGroups) break;
                }
            }
        }

        int CountActiveSocialGroups()
        {
            int count = 0;
            for (int i = 0; i < groups.Count; i++)
            {
                var m = groups[i].members;
                for (int j = 0; j < m.Length; j++)
                {
                    if (m[j] != null && m[j].IsInSocialState)
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        bool TryStartGroupInteraction(SocialGroup g)
        {
            // Verifica que al menos 2 miembros estén disponibles (sentados y sin otra interacción social)
            int availableCount = 0;
            for (int i = 0; i < g.members.Length; i++)
            {
                if (g.members[i] != null && g.members[i].IsAvailableForSocial)
                    availableCount++;
            }
            if (availableCount < 2) return false;

            float duration = Random.Range(3.6f, 6.2f);

            // Trabajo colaborativo alrededor de la laptop del anfitrión
            if (g.allowSharedLaptop && Random.value < sharedLaptopChance)
            {
                var host = g.members[g.hostIndex];
                if (host != null && host.IsAvailableForSocial && host.HasLaptop)
                {
                    Vector3 sharedScreen = host.ScreenFocusWorldPos;
                    // El anfitrión trabaja/señala su laptop mientras interactúa con un compañero
                    Act1StudentSeatedPosture primaryPartner = null;
                    for (int i = 0; i < g.members.Length; i++)
                    {
                        if (i == g.hostIndex) continue;
                        var m = g.members[i];
                        if (m == null || !m.IsAvailableForSocial) continue;
                        if (primaryPartner == null) primaryPartner = m;

                        // Uno puede señalar la pantalla del anfitrión; otro observa atentamente
                        bool point = (i == 0 && Random.value < 0.5f) || (g.members.Length == 2 && Random.value < 0.55f);
                        if (point)
                            m.StartPointAtScreen(host, sharedScreen, duration);
                        else
                            m.StartCollaborateWatch(host, sharedScreen, duration);
                    }

                    if (primaryPartner != null)
                    {
                        if (Random.value < 0.45f)
                            host.StartPointAtScreen(primaryPartner, sharedScreen, duration);
                        else
                            host.StartConverseSpeaker(primaryPartner, duration, true);
                        return true;
                    }
                }
            }

            // Conversación directa entre dos compañeros disponibles del grupo
            Act1StudentSeatedPosture a = null, b = null;
            for (int i = 0; i < g.members.Length; i++)
            {
                var m = g.members[i];
                if (m == null || !m.IsAvailableForSocial) continue;
                if (a == null) a = m;
                else { b = m; break; }
            }
            if (a == null || b == null) return false;

            if (Random.value < 0.5f) { var tmp = a; a = b; b = tmp; }

            if (a.HasLaptop && Random.value < 0.35f)
            {
                a.StartPointAtScreen(b, a.ScreenFocusWorldPos, duration);
                b.StartCollaborateWatch(a, a.ScreenFocusWorldPos, duration);
            }
            else
            {
                a.StartConverseSpeaker(b, duration, false);
                b.StartConverseListener(a, duration);
            }
            return true;
        }
    }
}
