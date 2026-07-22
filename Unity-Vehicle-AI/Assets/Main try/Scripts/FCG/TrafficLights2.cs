
// using System.Collections;
// using System.Collections.Generic;
// using UnityEngine;

// namespace FCG
// {
//     public class TrafficLights2 : MonoBehaviour
//     {
//         private float countTime = 0;
//         private int step = 0;

//         private int status;

//         public TrafficLight trafficLight_N;
//         public TrafficLight trafficLight_S;
//         public TrafficLight trafficLight_E;
//         public TrafficLight trafficLight_W;

//         // Use this for initialization
//         void Start()
//         {

//             countTime = 0;
//             step = 0;

//             status = (Random.Range(1, 8) < 4) ? 13 : 31;

//             EnabledObjects(status);

//             InvokeRepeating(nameof(TrafficLightTurn), Random.Range(0, 4), 1);


//         }



//         private void TrafficLightTurn()
//         {
//             countTime += 1;

//             if (step == 0)
//             {

//                 if (countTime > 16) // How many seconds will the signal turn red or green
//                 {
//                     countTime = 0;
//                     step = 1;

//                     if (status == 13)
//                         status = 12;
//                     else if (status == 31)
//                         status = 21;

//                     EnabledObjects(status);

//                 }

//             }
//             else if (step == 1)
//             {

//                 if (countTime >= 5)  //How many seconds will the signal turn yellow 
//                 {
//                     countTime = 0;
//                     step = 2;

//                     if (status == 12)
//                         status = 41;
//                     else if (status == 21)
//                         status = 14;
//                     EnabledObjects(44);

//                 }

//             }
//             else if (step == 2)
//             {

//                 if (countTime >= 7) // How many seconds will it be open for pedestrians to cross the street?
//                 {
//                     countTime = 0;
//                     step = 0;

//                     if (status == 14)
//                         status = 13;
//                     else if (status == 41)
//                         status = 31;

//                     EnabledObjects(status);
//                 }

//             }


//         }


//         void EnabledObjects(int st)
//         {

//             if (trafficLight_N)
//                 trafficLight_N.SetStatus(st.ToString().Substring(0, 1));

//             if (trafficLight_S)
//                 trafficLight_S.SetStatus(st.ToString().Substring(0, 1));

//             if (trafficLight_E)
//                 trafficLight_E.SetStatus(st.ToString().Substring(1, 1));

//             if (trafficLight_W)
//                 trafficLight_W.SetStatus(st.ToString().Substring(1, 1));

//         }

//     }
// }

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FCG
{
    public class TrafficLights2 : MonoBehaviour
    {
        public TrafficLight trafficLight_N;
        public TrafficLight trafficLight_S;
        public TrafficLight trafficLight_E;
        public TrafficLight trafficLight_W;

        private int currentPhase = 0; // 0=N, 1=E, 2=S, 3=W
        private int lightStep = 0; // 0=Green, 1=Yellow, 2=All Red Clearance
        private float countTime = 0;

        void Start()
        {
            currentPhase = Random.Range(0, 4);
            UpdateLights();
            InvokeRepeating(nameof(TrafficLightTurn), 1, 1);
        }

        private void TrafficLightTurn()
        {
            countTime++;
            
            if (lightStep == 0) // Green Phase
            {
                if (countTime >= 12) // Green light duration
                {
                    countTime = 0;
                    lightStep = 1;
                    UpdateLights();
                }
            }
            else if (lightStep == 1) // Yellow Phase
            {
                if (countTime >= 4) // Yellow light duration
                {
                    countTime = 0;
                    lightStep = 2;
                    UpdateLights();
                }
            }
            else if (lightStep == 2) // All Red Phase (Intersection Clearance)
            {
                if (countTime >= 3) // Wait 3 seconds for the intersection to clear
                {
                    countTime = 0;
                    lightStep = 0;
                    currentPhase = (currentPhase + 1) % 4; // Rotate to the next direction
                    UpdateLights();
                }
            }
        }

        void UpdateLights()
        {
            // Default all lights to Red ("1")
            string n = "1", e = "1", s = "1", w = "1";

            if (lightStep == 0) // Assign Green ("3") to the active phase
            {
                if (currentPhase == 0) n = "3";
                else if (currentPhase == 1) e = "3";
                else if (currentPhase == 2) s = "3";
                else if (currentPhase == 3) w = "3";
            }
            else if (lightStep == 1) // Assign Yellow ("2") to the active phase
            {
                if (currentPhase == 0) n = "2";
                else if (currentPhase == 1) e = "2";
                else if (currentPhase == 2) s = "2";
                else if (currentPhase == 3) w = "2";
            }
            // If lightStep == 2, all remain Red ("1") to let cars clear the box

            if (trafficLight_N) trafficLight_N.SetStatus(n);
            if (trafficLight_E) trafficLight_E.SetStatus(e);
            if (trafficLight_S) trafficLight_S.SetStatus(s);
            if (trafficLight_W) trafficLight_W.SetStatus(w);
        }
    }
}