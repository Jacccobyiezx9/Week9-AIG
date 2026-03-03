using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using Unity.VisualScripting;
using System;

public class EnemyAI : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform[] waypoints;

    [SerializeField] private float detectionRange;
    [SerializeField] private float loseRange;

    [SerializeField] private float waypointTolerance; //How close is "arrived"
    [SerializeField] private float idleAtWaypointSeconds; //Break between patrols

    private NavMeshAgent agent;

    //Behavioral tree basic types
    private enum NodeStates
    {
        Success,
        Failure,
        Running
    }
    //Success = Node completed its job, the condition was true OR action was finished
    //Failure = The action can't be executed
    //Running = The node is still in progress, i.e moving, waiting, or charging
    
    private abstract class Node
    {
        public abstract NodeStates Tick();
    }

    private class Selector : Node
    {
        private readonly List<Node> children;

        public Selector(List<Node> children) => this.children = children;
        public override NodeStates Tick()
        {
            foreach(Node child in children)
            {
                var state = child.Tick();
                if (state == NodeStates.Success) return NodeStates.Success;
                if (state == NodeStates.Running) return NodeStates.Running;
            }
            return NodeStates.Failure;
        }
    }
    private class Sequence : Node
    {
        private readonly List<Node> children;

        public Sequence(List<Node> children) => this.children = children;
        public override NodeStates Tick()
        {
            foreach(Node child in children)
            {
                var state = child.Tick();
                if (state == NodeStates.Failure) return NodeStates.Failure;
                if (state == NodeStates.Running) return NodeStates.Running;

            }
            return NodeStates.Success;
        }
    }

    private class ActionNode : Node
    {
        private readonly Func<Node> action; //Stores a function that return NodeStates (Condition or action)
        public ActionNode(Func<Node> action) => this.action = action; //Constructor sets the delegate
        public override NodeStates Tick() => action;
        
    }

    //AI State Variables
    private bool isChasing;
    private int waypointsIndex;
    private float idleTimer;

    //Root behavior tree node
    private Node root; //top of the behavior tree

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        //build a small behavioral tree
        //root selector
        //chase sequence (if detected -> chase)
        //patrol points (if has patrol points -> patrol)
        //else idle

        var chaseSequence = new Sequence (new List<Node>
        {
            new ActionNode(IsTargetDetected),
            new ActionNode(ChaseTarget)

        });
        var patrolSequence = new Sequence (new List<Node>
        {
            new ActionNode(HasPatrolPoints),
            new ActionNode(ChaseTarget)

        });
        var idleAction = new ActionNode(Idle);

        root = new Selector(new List<Node> //Build root selector with priority ordering
        {
            chaseSequence,   //Highest prio
            patrolSequence,    
            idleAction
        });
    }

    // Update is called once per frame
    void Update()
    {
        root.Tick(); //run the behavior tree/decision
    }

    private NodeStates IsTargetDetected()
    {
        if (player == null) return NodeStates.Failure;
        float d = Vector3.Distance(transform.position, player.position);

        if (!isChasing)
        {
            if (d < detectionRange)
            {
                isChasing = true;
                return NodeStates.Success;
            }
            return NodeStates.Failure   ;
        }
        else
        {
            if (d <=loseRange) return NodeStates.Success;
            isChasing = false;
            return NodeStates.Failure;
        }
    }

    private NodeStates ChaseTarget()
    {
        if (player == null) return NodeStates.Failure;
        agent.isStopped = false;
        agent.SetDestination(player.position);
        return NodeStates.Running;
    }

    private NodeStates HasPatrolPoints()
    {
        if(waypoints == null || waypoints.Length == 0) return NodeStates.Failure;
        return NodeStates.Success;
    }

    private NodeStates Patrol()
    {
        if (isChasing) return NodeStates.Failure;
        Transform current = waypoints[waypointsIndex];
        if(current == null) return NodeStates.Failure;

        if(idleTimer < 0f)
        {
            agent.isStopped = true;
            idleTimer -= Time.deltaTime;
            return NodeStates.Running;
        }
    }
}
