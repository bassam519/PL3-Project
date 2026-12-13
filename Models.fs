namespace StudentGradesManagement

type UserRole = Admin | Viewer

type Student =
    { Id: int
      Name: string
      Grades: float list }

type ClassStatistics =
    { TotalStudents: int
      ClassAverage: float
      PassedStudents: int
      FailedStudents: int
      PassRate: float
      FailRate: float
      HighestGrade: float option
      LowestGrade: float option
      TopStudents: Student list
      LowestAverageStudents: Student list }

module SampleData =
    let students =
        [ { Id = 1; Name = "Ahmed"; Grades = [ 85.0; 90.0; 80.0 ] }
          { Id = 2; Name = "Mohamed"; Grades = [ 70.0; 75.0; 65.0 ] }
          { Id = 3; Name = "Sara"; Grades = [ 95.0; 100.0; 90.0 ] }
          { Id = 4; Name = "Mina"; Grades = [ 40.0; 35.0; 45.0 ] }
          { Id = 5; Name = "Mariam"; Grades = [ 60.0; 55.0; 65.0 ] } ]
