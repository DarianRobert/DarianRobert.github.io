namespace KnownSky.Core;

public static class Sample
{
    public static readonly Guid FirstSystem = new("8316155d-bd31-4677-9e35-0bca3cd0b7ae");
    public static readonly Guid FirstPlanet = new("5b597f96-ee31-428e-b23a-902c77a23bb7");
    public static Atlas Create(string? exampleImage = null)
    {
        var atlas = Atlas.CreateEmpty();
        Topic Add(string title, Topic? parent, int variant, string note)
        {
            var t = atlas.Add(title, parent?.Id, variant: variant);
            if (note.Length > 0)
                t.Notes.Add(NoteBlock.Paragraph(note));
            return t;
        }

        atlas.Levels.Add(new() { Name = "Worked example", Body = Body.Asteroid });
        var ml = Add("Machine Learning", null, 0, "Methods for learning patterns from examples. Explore a star to open one of the subject’s topics.");
        var stats = Add("Statistics", null, 1, "Tools for reasoning under uncertainty.");
        ml.Art = new(2,0,0); stats.Art = new(3,2,1);
        var classification = Add("Classification", ml, 0, "A classifier uses information about an observation to predict a category. The planets in this system are different ways to make that decision.");
        classification.Id = FirstSystem;
        var eval = Add("Model evaluation", ml, 1, "Use held-out observations to check how well predictions generalise.");
        var features = Add("Feature engineering", ml, 2, "Choose and transform the inputs that a model sees.");
        var trees = Add("Decision trees", classification, 0, "");
        trees.Id = FirstPlanet;
        trees.Recall = new()
        {
            Question = "What does it mean for a leaf to be pure?",
            Answer = "All training observations in that leaf belong to the same class."
        };
        trees.Notes.Add(NoteBlock.Paragraph("A decision tree predicts a class by asking a sequence of questions about an observation. Each answer sends it down a different branch."));
        trees.Notes.Add(NoteBlock.Heading("A simple split"));
        if (exampleImage != null)
        {
            var diagram = NoteBlock.Picture(exampleImage, "A tree with one split and two leaf nodes.");
            diagram.Marks.Add(new(DiagramTool.Label, [new(.07,.36)], "80% takes this branch", 3));
            diagram.Marks.Add(new(DiagramTool.Arrow, [new(.125,.50),new(.244,.50)], "", 3));
            trees.Notes.Add(diagram);
        }
        trees.Notes.Add(NoteBlock.Paragraph("Suppose a study group predicts whether a learner will pass a practice quiz. A split on practice score might separate the two classes. Check the result on new learners before trusting the rule."));
        var bayes = Add("Naïve Bayes", classification, 1, "Combine prior probabilities with the likelihood of each feature given the class. The model assumes that the features are conditionally independent given the class.");
        var neighbours = Add("Nearest neighbours", classification, 2, "Predict from nearby labelled observations. The choice of distance and the scale of the features matter.");
        var logistic = Add("Logistic regression", classification, 3, "Estimate the probability of a class, then use a threshold to turn that probability into a decision.");
        var entropy = Add("Entropy", trees, 0, "Entropy measures the uncertainty of a class distribution. A node containing only one class has zero entropy.");
        Add("Worked split", entropy, 0, "If a node has equal counts in two classes, its entropy is one bit. A split into two pure children removes that uncertainty.");
        Add("Pruning", trees, 1, "Pruning simplifies a tree to reduce its sensitivity to the training data.");
        var matrix = Add("Confusion matrix", eval, 0, "Count predictions against actual classes. Every observation contributes to exactly one cell.");
        Add("Scaling", features, 3, "Put numerical features on comparable scales when distance determines similarity.");
        var probability = Add("Probability", stats, 1, "Represent uncertainty numerically and update it when evidence arrives.");
        var rule = Add("Bayes’ theorem", probability, 2, "Posterior probability is proportional to likelihood multiplied by prior probability.");
        rule.AddCard(new() { Format=QuestionFormat.Cloze, Question="The posterior is proportional to likelihood multiplied by the ___.",
            Answer="prior", Explanation="The prior gives the starting weight of a hypothesis before the new evidence." });
        matrix.AddCard(new() { Format=QuestionFormat.MultipleChoice, Question="A spam filter flags a genuine message. Which outcome is this?",
            Choices=["True positive","False positive","False negative","True negative"], Answer="False positive",
            Explanation="Spam is the positive class. The filter predicted positive for an actually negative message." });
        atlas.Link(bayes.Id, rule.Id, "Uses");
        atlas.Link(trees.Id, matrix.Id, "Evaluated with");
        atlas.Constellations.Add(new() { Name = "Exam revision", Members = [classification.Id, eval.Id, probability.Id] });
        trees.AddCard(new() { Question = "What do internal nodes represent?", Answer = "Each internal node tests a feature and sends the observation down the matching branch.", Rating = RecallRating.Confident });
        entropy.AddCard(new() { Question = "What is the entropy of a pure node?", Answer = "Zero bits, because the class is certain.", Rating = RecallRating.Confident });
        bayes.AddCard(new() { Question = "What independence assumption does Naïve Bayes make?", Answer = "Features are conditionally independent given the class." });
        neighbours.AddCard(new() { Question = "Why scale features before comparing distances?", Answer = "A feature with larger numerical units could otherwise dominate the distance.", Rating = RecallRating.Confident });
        var csharp = Add("C# fundamentals", null, 0, "Trace how small programs behave, then turn your predictions into recall questions.");
        var collections = Add("Collections", csharp, 2, "Choose a collection based on how you access, add and remove values.");
        var lists = Add("Lists and arrays", collections, 3, "A list grows as you add elements. An array has a fixed length.");
        var indexing = Add("Indexing", lists, 1, "Indexes start at zero. A list's last index is Count minus one.");
        var last = Add("Last valid index", indexing, 0, "For three elements the valid indexes are 0, 1 and 2.");
        var trace = Add("Trace a list access", last, 1, "var scores = new List<int> { 4, 7, 9 };\nint last = scores[scores.Count - 1];");
        trace.Notes.Add(NoteBlock.Heading("Trace it"));
        trace.Notes.Add(NoteBlock.Paragraph("Count is 3, so the index is 2. The element at index 2 is 9."));
        trace.AddCard(new() { Question = "Which value does scores[scores.Count - 1] return for [4, 7, 9]?", Answer = "9. Count is 3 and the last valid index is 2." });
        return atlas;
    }
}
