import { mkdir, writeFile } from 'node:fs/promises'
import { dirname } from 'node:path'
import { test as setup } from '@playwright/test'
import { loginThroughApi, registerMember, type Student } from './support/api.ts'
import { STUDENT_FILE } from './support/env.ts'
import { TEST_PASSWORD, uniqueEmail, uniqueName } from './support/testData.ts'

// The only place that creates the shared Student: one registration, one API login (1 "login" permit), then its
// email and access token are saved. The specs that start logged in take `test` from support/test.ts.
setup('Given_NewStudent_When_LoggingInOnceThroughTheApi_Then_TheStudentIsSaved', async () => {
  const email = uniqueEmail()
  await registerMember(uniqueName(), email, TEST_PASSWORD)
  const { token } = await loginThroughApi(email, TEST_PASSWORD)

  await mkdir(dirname(STUDENT_FILE), { recursive: true })
  await writeFile(STUDENT_FILE, JSON.stringify({ email, token } satisfies Student))
})
