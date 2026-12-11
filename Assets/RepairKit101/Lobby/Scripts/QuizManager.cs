using UnityEngine;

// Stores information for one question
[System.Serializable]
public class QuizQuestion
{
    public string question;
    public string[] answers;
    public int correctAnswer;
}

public class QuizManager : MonoBehaviour
{
    public QuizQuestion[] questions;

    int currentQuestion = 0;
    int correctAnswers = 0;

    const float passingScore = 65f;
    public float tirednessPerQuiz = 10f;
    public float tirednessPerWrongAnswer = 10f;

    // Reset the quiz
    public void StartQuiz()
    {
        currentQuestion = 0;
        correctAnswers = 0;
    }

    // Check the selected answer
    public void SubmitAnswer(int selectedAnswer)
    {
        if (questions == null || questions.Length == 0 || IsFinished())
        {
            return;
        }

        if (selectedAnswer < 0 ||
            selectedAnswer >= questions[currentQuestion].answers.Length)
        {
            return;
        }

        if (selectedAnswer == questions[currentQuestion].correctAnswer)
        {
            correctAnswers++;
        }
        else if (PlayerStats.Instance != null)
        {
            PlayerStats.Instance.AddTiredness(tirednessPerWrongAnswer);
        }

        currentQuestion++;
    }

    // Calculate the percentage
    public float CalculateScore()
    {
        if (questions == null || questions.Length == 0)
        {
            return 0f;
        }

        return (float)correctAnswers / questions.Length * 100f;
    }

    // Check if the quiz is finished
    public bool IsFinished()
    {
        return questions != null &&
               questions.Length > 0 &&
               currentQuestion >= questions.Length;
    }

    // Check if the player passed
    public bool HasPassed()
    {
        return IsFinished() && CalculateScore() >= passingScore;
    }
}