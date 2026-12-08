# The Ember Guardian - règles pour Claude

Ces règles s'appliquent à tout le code écrit ou modifié dans ce projet.

## Règle principale

- Garder le style de code existant du projet : avant d'écrire, regarder comment c'est déjà fait dans les scripts voisins (nommage, structure, patterns, mise en forme) et faire pareil.
- En cas de doute entre une convention habituelle et ce qui existe dans le projet, c'est l'existant qui prime.

## Style de code

- Jamais d'opérateur ternaire (`? :`) : toujours des blocs `if` / `else`.
- Commentaires en ASCII uniquement (pas d'accents ni de caractères spéciaux dans les commentaires).
- Héritage : 3 niveaux maximum.

## Events

- Toujours `EventHandler` ou `EventHandler<OnXxxEventArgs>`, avec des classes `OnXxxEventArgs : EventArgs`.
- Jamais de `UnityEvent`, jamais de `event Action`, jamais de `nameof`.

## Gestion des erreurs

- Pas de fallback silencieux : une situation anormale doit produire une erreur visible (`Debug.LogError`).

## Sauvegarde

- Le chargement passe par des méthodes `LoadX` dédiées et des events `OnXLoaded`.
- Ne pas repasser par les fonctions runtime pour restaurer un état sauvegardé.

## Méthode de travail

- Implémentation la plus simple possible.
- Corrections ciblées plutôt que refactoring.
- Signaler les décisions de design ambiguës à l'utilisateur avant de coder.

## Fichiers interdits

- Ne jamais toucher aux fichiers `.meta`.
- Ne jamais toucher au dossier `Library`.
