# The Commons Game

A turn-based sustainability simulation developed in Unity using C#. The project models a shared natural resource in which two competing settlements must manage their economies while maintaining the environmental conditions required for survival.

This project explores the **Tragedy of the Commons** through resource management, rule-based AI decision-making, environmental simulation and economic trade-offs.

## Overview

The game simulates two settlements, controlled by the player and an AI opponent, that depend on a shared pasture. Each settlement manages its own sheep population, currency and buildings, while both populations consume grass from the same resource.

Sheep generate income, and buildings contribute to the settlement's score. However, increasing the sheep population also increases grazing pressure. If combined consumption exceeds the pasture's regeneration capacity, grass availability and pasture health decline.

The simulation creates a conflict between short-term economic growth and long-term resource sustainability. Players must manage their settlement's development while accounting for the environmental consequences of their decisions.

The game runs for a maximum of 20 turns by default. At the end of the simulation, the settlements are compared using their village scores, with remaining coins acting as a tie-breaker. If pasture health falls below a defined collapse threshold, the simulation ends in environmental failure.

## Gameplay and Simulation Architecture

The simulation follows a turn-based execution model. Player actions and AI decisions are collected before being processed together during turn resolution.

The main gameplay actions include:

- **Buy sheep:** Spend coins to increase the settlement's sheep population.
- **Sell sheep:** Reduce the sheep population in exchange for coins.
- **Repair pasture:** Spend resources to restore pasture health.
- **Construct buildings:** Invest in structures that increase village score but introduce maintenance costs.
- **Propose a truce:** Establish restrictions on sheep purchases and pasture maintenance.
- **End turn:** Execute the pending actions and update the simulation state.

During turn resolution, the game applies settlement actions, evaluates truce compliance, updates pasture conditions, calculates feeding outcomes, awards income, deducts maintenance and checks termination conditions.

## Environmental Resource Model

The pasture is implemented as a shared resource with its own state and update rules.

Its properties include:

- Current grass quantity.
- Maximum grass capacity.
- Grass regeneration rate.
- Grass consumption per sheep.
- Pasture health.
- Environmental damage.
- Natural health recovery.

Grass regenerates over time, while sheep consume available grass during each turn. When combined grazing demand exceeds available grass, the feeding system calculates the proportion of food available and applies consequences to the settlements.

Overgrazing damages pasture health and can result in sheep losses. The pasture can also recover through natural regeneration and explicit repair actions.

This model connects the economic decisions of both settlements to the state of a shared environmental resource.

## AI Decision-Making

The opponent is implemented using a rule-based decision system in C#.

Rather than using a trained machine learning model, the AI evaluates the current simulation state against a set of predefined conditions and decision priorities.

Its decision-making considers:

- Current pasture health and grass availability.
- Its own sheep population.
- The player's sheep population.
- Available currency and expected income.
- Building costs and maintenance obligations.
- Environmental pressure caused by grazing.
- The financial sustainability of potential investments.

The AI can purchase or sell sheep, repair the pasture and construct buildings depending on the current conditions.

A sustainability check is also used when evaluating building purchases. This considers expected income, future maintenance costs and a minimum financial reserve, rather than evaluating affordability based only on the initial purchase price.

This allows the AI's actions to respond to changes in both the economic and environmental state of the simulation.

## Truce and Cooperation System

The game includes a truce mechanism that introduces cooperation between otherwise competing settlements.

A truce can define:

- Restrictions on the number of sheep that can be purchased.
- An interval between permitted sheep purchases.
- Pasture repair requirements associated with purchasing sheep.

The game evaluates compliance during turn resolution and tracks whether the agreement remains active or has been broken.

This system introduces an additional decision layer in which settlements can accept restrictions on their economic activity in exchange for more controlled use of the shared resource.

## Economic System and Buildings

Each settlement maintains its own sheep population, coins and constructed buildings.

Buildings contribute to village score but also require ongoing maintenance. Their costs and values are stored as building data.

| Building | Cost | Score | Maintenance |
|---|---:|---:|---:|
| Garden | 4 | 2 | 1 |
| Fountain | 6 | 3 | 1 |
| Statue | 8 | 4 | 2 |
| Library | 10 | 5 | 2 |

This creates a resource allocation problem. Currency must be distributed between settlement development, sheep purchases, pasture repairs and recurring maintenance.

The economy is therefore connected to both the scoring system and the environmental simulation.

## Code Structure and Architecture

The project separates the central simulation logic from UI event handling.

### `CommonsGameManager.cs`

The main game controller. It manages the simulation state and coordinates the different gameplay systems.

Its responsibilities include:

- Initialising and maintaining player and AI settlement data.
- Managing sheep populations, currency and buildings.
- Processing pending player actions.
- Generating AI actions.
- Resolving turns.
- Calculating income and maintenance.
- Updating pasture resources and environmental health.
- Evaluating truce compliance.
- Managing scoring and game termination.
- Updating UI information and gameplay logs.
- Controlling tutorial progression.
- Exporting simulation data to CSV.

### `CommonsUI.cs`

The UI interaction layer. It connects Unity UI button events to the methods exposed by the game manager.

It handles interactions such as:

- Buying and selling sheep.
- Repairing the pasture.
- Opening and selecting buildings.
- Managing truce interactions.
- Ending turns and restarting the simulation.
- Navigating the tutorial.

Keeping UI event handling separate from the main simulation logic reduces the amount of gameplay logic contained in interface callbacks.

### Core Classes

The game manager contains several classes that represent the main simulation entities and data structures.

| Class | Responsibility |
|---|---|
| `Home` | Represents a settlement and manages its sheep, coins, buildings, income, scoring and maintenance. |
| `Pasture` | Models grass availability, regeneration, grazing, environmental damage and recovery. |
| `PlayerAction` | Stores pending actions before turn resolution. |
| `BuildingData` | Stores building costs, score values and maintenance requirements. |
| `FeedResult` | Represents the outcome of the feeding calculation. |

These classes organise the simulation around distinct responsibilities and provide a structured representation of the game's state.

## Turn Resolution

Turn resolution is the central process that connects the game's different systems.

The resolution sequence includes:

1. Applying the player's and AI's selected actions.
2. Evaluating truce compliance.
3. Updating pasture regeneration and recovery.
4. Calculating grass consumption and feeding outcomes.
5. Applying overgrazing damage and sheep losses where necessary.
6. Awarding settlement income.
7. Deducting building maintenance.
8. Recording the turn's state and actions.
9. Checking for environmental collapse or the maximum turn limit.

Processing both settlements within the same turn ensures that their actions affect the shared resource as part of one simulation cycle.

## Data Logging and CSV Export

The game includes a CSV export system for recording simulation data.

The exported information includes:

- Turn number.
- Player and AI sheep populations.
- Player and AI currency.
- Village scores.
- Building information.
- Grass availability.
- Pasture health.
- Overgrazing and sheep deaths.
- Repair and building actions.
- Truce information.

The CSV file is written using C# file handling through `System.IO` and stored in Unity's `Application.persistentDataPath`.

This provides a structured record of simulation outcomes that can be used for reviewing gameplay, examining resource changes and comparing different strategies.

## Tutorial and User Interface

The project includes a six-page tutorial system covering:

1. Introduction.
2. Game objectives.
3. Available actions.
4. Environmental rules.
5. Building costs and maintenance.
6. Winning conditions.

The interface uses Unity UI components and TextMeshPro.

The game manager controls tutorial progression and updates relevant game information, while the UI script forwards user interactions to the appropriate game manager methods.

Separate player, AI and system logs are also maintained to communicate actions and simulation events.

## Technologies and Programming Concepts

**Technologies:**

- C#
- Unity Engine
- Unity UI and Canvas
- TextMeshPro
- `System.IO`
- CSV data export

**Programming concepts implemented:**

- Object-oriented programming.
- Class-based simulation modelling.
- Resource and economy management.
- Rule-based AI decision-making.
- Turn-based state transitions.
- Environmental system modelling.
- Conditional logic and constraint validation.
- Event-driven UI interaction.
- Game state management.
- Data logging and file handling.

## Running the Project

The project is designed to run inside the Unity Editor.

1. Clone or download the repository.
2. Open the project through Unity Hub.
3. Open the scene containing the game.
4. Check that the required UI references are assigned in the Inspector.
5. Ensure the `CommonsGameManager` and `CommonsUI` components are correctly connected.
6. Press Play to run the simulation.

The C# scripts require the corresponding Unity scene, UI configuration and supporting project assets to function correctly.

## Limitations and Future Development

The AI currently uses predefined rules and conditions. It does not use machine learning or modify its decision-making rules through training.

The environmental model is also a simplified representation of a shared natural resource. It focuses on grass availability, grazing pressure, pasture health and recovery rather than modelling a complete ecosystem.

Potential future improvements include:

- Expanding the environmental model with additional resource variables.
- Implementing more complex AI strategies and difficulty levels.
- Introducing additional cooperation and negotiation mechanics.
- Developing visual analytics for exported simulation data.
- Adding more detailed environmental feedback.
- Supporting comparisons between different AI strategies.
- Improving the balance between economic incentives and environmental constraints.

## Project Objective

The project demonstrates how a real-world sustainability problem can be represented through an interactive software simulation.

It combines resource management, economic decision-making, rule-based AI, environmental modelling and data collection within a Unity game architecture.

The implementation focuses on modelling the relationship between individual decisions, shared resource consumption and long-term environmental sustainability.
