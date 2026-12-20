using System;
using System.Threading;
using AIDrivenFW.Core;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace AIDrivenFW.API
{
    /// <summary>Chooses a combat action with a local Ollama System One model.</summary>
    public sealed class OllamaCombatDecision
    {
        private const string Endpoint = "http://127.0.0.1:11434/v1/systemone";

        public enum Action
        {
            Heal,
            Attack
        }

        /// <summary>Bind a status display to this instance before requesting a decision.</summary>
        public GenAI StatusSource { get; } = new GenAI(new HttpJsonExecutor(Endpoint, ReadChoice));

        public async UniTask<Action> ChooseAsync(string state, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(state))
                throw new ArgumentException("A game state is required.", nameof(state));

            string request = JsonUtility.ToJson(new Request { state = state });
            string choice = await StatusSource.Generate(request, ct: cancellationToken, retryAfterInitialization: false);
            return choice == "heal" ? Action.Heal : Action.Attack;
        }

        private static string ReadChoice(string json)
        {
            var answer = JsonUtility.FromJson<Response>(json)?.answers?.action;
            if (answer?.type != "choice" || (answer.choice != "heal" && answer.choice != "attack"))
                throw new InvalidOperationException("Ollama returned an invalid combat action.");

            return answer.choice;
        }

        [Serializable]
        private sealed class Request
        {
            public string model = "tev1:0.8b";
            public string state;
            public Questions questions = new Questions();
        }

        [Serializable]
        private sealed class Questions
        {
            public Question action = new Question();
        }

        [Serializable]
        private sealed class Question
        {
            public string type = "choice";
            public string instructions = "Choose the best available action for the player this turn.";
            public Criteria criteria = new Criteria();
        }

        [Serializable]
        private sealed class Criteria
        {
            public string heal = "Restore the player's health to survive.";
            public string attack = "Attack the enemy when healing is unnecessary or unavailable.";
        }

        [Serializable]
        private sealed class Response
        {
            public Answers answers;
        }

        [Serializable]
        private sealed class Answers
        {
            public Answer action;
        }

        [Serializable]
        private sealed class Answer
        {
            public string type;
            public string choice;
        }
    }
}
