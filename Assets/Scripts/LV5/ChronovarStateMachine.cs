using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChronovarStateMachine : MonoBehaviour
{
    public ChronovarState activeState;
    public ChronovarPhase1 phase1State;
    public ChronovarPhase2 phase2State;
    public ChronovarPhase3 phase3State;
    public int phase= 1;
    private Chronovar chronovar;
    public void ResetToPhaseOne()
    {
        if (chronovar == null) return;
        if (activeState != null) { activeState.StopAllCoroutines(); activeState.Exit(); }
        activeState = null;
        enabled = true;
        ChangeState(phase1State);
    }
    public void ChangeState(ChronovarState newState)
    {
        if (newState == null || newState == activeState || chronovar == null || chronovar.isDead) return;
        if (activeState != null)
        {
            activeState.StopAllCoroutines();
            activeState.Exit();
        }
        chronovar.CancelAttacks();
        
        activeState = newState;
        phase = newState == phase3State ? 3 : newState == phase2State ? 2 : 1;

        if (activeState != null)
            activeState.EnterState();
    }
    // Start is called before the first frame update
    void Start()
    {
        chronovar = GetComponent<Chronovar>();
        if (phase1State == null) phase1State = GetComponent<ChronovarPhase1>();
        if (phase2State == null) phase2State = GetComponent<ChronovarPhase2>();
        if (phase3State == null) phase3State = GetComponent<ChronovarPhase3>();
        if (chronovar == null || phase1State == null || phase2State == null || phase3State == null)
        {
            Debug.LogError("Chronovar requires all three phase components.", this);
            enabled = false;
            return;
        }
        phase1State.Initialize(chronovar, this);
        phase2State.Initialize(chronovar, this);
        phase3State.Initialize(chronovar, this);

        // Start Phase1
        activeState = null;
        ChangeState(phase1State);

    }

    // Update is called once per frame
    void Update()
    {
        if (activeState != null && chronovar != null && !chronovar.isDead && chronovar.player != null)
            activeState.UpdateState();
    }
}
