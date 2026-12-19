import { describe, expect, it } from 'vitest'
import { ApiError } from '../../api/errors'
import { t } from '../../test/render'
import { placeCategoryError } from './errors'

describe('placeCategoryError', () => {
  it('given Category.DisplayNameEmpty when placed then shows the displayName error', () => {
    expect(placeCategoryError(new ApiError(400, 'Category.DisplayNameEmpty', ''))).toEqual({
      fields: { displayName: t('adminCategories.error.DisplayNameEmpty') },
      form: null,
    })
  })

  it('given Category.DisplayNameTooLong when placed then shows the displayName error', () => {
    expect(placeCategoryError(new ApiError(400, 'Category.DisplayNameTooLong', ''))).toEqual({
      fields: { displayName: t('adminCategories.error.DisplayNameTooLong') },
      form: null,
    })
  })

  it('given Category.DescriptionTooLong when placed then shows the description error', () => {
    expect(placeCategoryError(new ApiError(400, 'Category.DescriptionTooLong', ''))).toEqual({
      fields: { description: t('adminCategories.error.DescriptionTooLong') },
      form: null,
    })
  })

  it('given Category.LastActive when placed then shows the last active form alert', () => {
    expect(placeCategoryError(new ApiError(409, 'Category.LastActive', ''))).toEqual({
      fields: {},
      form: t('adminCategories.error.LastActive'),
    })
  })

  it('given Category.IsActiveRequired when placed then shows the IsActiveRequired form alert', () => {
    expect(placeCategoryError(new ApiError(400, 'Category.IsActiveRequired', ''))).toEqual({
      fields: {},
      form: t('adminCategories.error.IsActiveRequired'),
    })
  })

  it('given Category.NotFound when placed then shows the not found form alert', () => {
    expect(placeCategoryError(new ApiError(404, 'Category.NotFound', ''))).toEqual({
      fields: {},
      form: t('adminCategories.error.NotFound'),
    })
  })

  it('given Http.403 when placed then shows the forbidden form alert', () => {
    expect(placeCategoryError(new ApiError(403, 'Http.403', ''))).toEqual({
      fields: {},
      form: t('adminCategories.error.Forbidden'),
    })
  })

  it('given Network.Unreachable when placed then shows the network form alert', () => {
    expect(placeCategoryError(new ApiError(0, 'Network.Unreachable', ''))).toEqual({
      fields: {},
      form: t('common.networkUnreachable'),
    })
  })

  it('given an unknown ApiError when placed then shows its message as a form alert', () => {
    expect(placeCategoryError(new ApiError(500, 'Other', 'ceva'))).toEqual({ fields: {}, form: 'ceva' })
  })
})
